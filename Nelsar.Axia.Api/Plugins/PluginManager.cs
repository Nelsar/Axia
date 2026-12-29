using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Nelsar.Axia.Contracts.Exceptions;
using Nelsar.Axia.Domain.Authorization;
using Nelsar.Axia.Domain.Exceptions;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Api.Plugins;

public sealed record InstalledPluginDto(
    string Id,
    string Name,
    string Version,
    string? Author,
    string? Description,
    bool Enabled,
    bool Loaded,
    string PackageSha256,
    DateTimeOffset InstalledAtUtc,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<string> Capabilities,
    PluginUiManifest? Ui);

public sealed record RuntimePluginDto(
    string Id,
    string Name,
    string Version,
    string? EntryUrl,
    IReadOnlyList<string> StyleUrls,
    IReadOnlyList<string> Permissions,
    PluginUiManifest? Ui);

/// <summary>
/// Manages the on-disk plugin store and hot load/unload lifecycle.
/// </summary>
public sealed class PluginManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private sealed class PluginStateRecord
    {
        public bool Enabled { get; set; } = true;
        public string PackageSha256 { get; set; } = string.Empty;
        public DateTimeOffset InstalledAtUtc { get; set; } = DateTimeOffset.UtcNow;
        public string InstalledBy { get; set; } = string.Empty;
    }

    private sealed class LoadedPluginEntry
    {
        public required PluginManifest Manifest { get; init; }
        public required PluginStateRecord State { get; init; }
        public required string Directory { get; init; }
        public PluginLoadContext? LoadContext { get; set; }
        public ServiceProvider? Services { get; set; }
        public IAxiaPlugin? Instance { get; set; }
    }

    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private readonly ConcurrentDictionary<string, LoadedPluginEntry> _plugins = new(StringComparer.OrdinalIgnoreCase);

    private readonly PluginsOptions _options;
    private readonly string _pluginsRoot;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IPluginHookRegistry _hookRegistry;
    private readonly DynamicPluginEndpointDataSource _endpointDataSource;
    private readonly ILogger<PluginManager> _logger;

    public PluginManager(
        IOptions<PluginsOptions> options,
        IWebHostEnvironment env,
        IHttpContextAccessor httpContextAccessor,
        IPluginHookRegistry hookRegistry,
        DynamicPluginEndpointDataSource endpointDataSource,
        ILogger<PluginManager> logger)
    {
        _options = options.Value;
        _pluginsRoot = Path.IsPathRooted(_options.Directory)
            ? _options.Directory
            : Microsoft.Extensions.Hosting.WindowsServices.WindowsServiceHelpers.IsWindowsService()
                ? Path.GetFullPath(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    "Nelsar.Axia",
                    _options.Directory))
                : Path.GetFullPath(Path.Combine(env.ContentRootPath, _options.Directory));
        _httpContextAccessor = httpContextAccessor;
        _hookRegistry = hookRegistry;
        _endpointDataSource = endpointDataSource;
        _logger = logger;
    }

    public async Task LoadAllAsync(CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
            return;

        if (_options.SeedBuiltInModules)
        {
            try
            {
                await SeedBuiltInModulesIfNeededAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping built-in module seeding in {PluginsRoot}.", _pluginsRoot);
            }
        }

        if (!Directory.Exists(_pluginsRoot))
            return;

        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(_pluginsRoot))
            {
                var manifestPath = Path.Combine(dir, "manifest.json");
                if (!File.Exists(manifestPath))
                    continue;

                try
                {
                    var manifest = JsonSerializer.Deserialize<PluginManifest>(
                        await File.ReadAllTextAsync(manifestPath, cancellationToken), JsonOptions);
                    if (manifest is null)
                        continue;

                    PluginPackageValidator.ValidateManifest(manifest);
                    var state = await ReadStateAsync(dir, cancellationToken);
                    var entry = new LoadedPluginEntry
                    {
                        Manifest = manifest,
                        State = state,
                        Directory = dir
                    };

                    _plugins[manifest.Id] = entry;
                    if (state.Enabled)
                        await ActivateInternalAsync(entry, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to load plugin from {PluginDir}.", dir);
                }
            }
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task<InstalledPluginDto> InstallPackageAsync(
        Stream archiveStream,
        string actor,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled)
            throw new DomainValidationException("Plugin subsystem is disabled.");

        if (!_options.AllowHotUpload)
            throw new PermissionDeniedException("Hot plugin upload is disabled by server configuration.");

        Directory.CreateDirectory(_pluginsRoot);
        var stagingDir = Path.Combine(_pluginsRoot, $".staging-{Guid.NewGuid():N}");

        try
        {
            var validated = PluginPackageValidator.ValidateAndExtract(archiveStream, stagingDir, _options);
            var pluginId = validated.Manifest.Id;
            var targetDir = Path.Combine(_pluginsRoot, pluginId);

            await _lifecycleLock.WaitAsync(cancellationToken);
            try
            {
                if (_plugins.TryGetValue(pluginId, out var existing))
                    await DeactivateInternalAsync(existing, cancellationToken);

                if (Directory.Exists(targetDir))
                    Directory.Delete(targetDir, recursive: true);

                Directory.Move(stagingDir, targetDir);

                var state = new PluginStateRecord
                {
                    Enabled = true,
                    PackageSha256 = validated.PackageSha256,
                    InstalledAtUtc = DateTimeOffset.UtcNow,
                    InstalledBy = actor
                };
                await WriteStateAsync(targetDir, state, cancellationToken);

                var entry = new LoadedPluginEntry
                {
                    Manifest = validated.Manifest,
                    State = state,
                    Directory = targetDir
                };
                _plugins[pluginId] = entry;

                await ActivateInternalAsync(entry, cancellationToken);
                return ToDto(entry);
            }
            finally
            {
                _lifecycleLock.Release();
            }
        }
        finally
        {
            if (Directory.Exists(stagingDir))
                Directory.Delete(stagingDir, recursive: true);
        }
    }

    public async Task<InstalledPluginDto?> EnableAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            if (!_plugins.TryGetValue(pluginId, out var entry))
                return null;

            if (!entry.State.Enabled)
            {
                entry.State.Enabled = true;
                await WriteStateAsync(entry.Directory, entry.State, cancellationToken);
                await ActivateInternalAsync(entry, cancellationToken);
            }

            return ToDto(entry);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task<InstalledPluginDto?> DisableAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            if (!_plugins.TryGetValue(pluginId, out var entry))
                return null;

            if (entry.State.Enabled)
            {
                entry.State.Enabled = false;
                await WriteStateAsync(entry.Directory, entry.State, cancellationToken);
                await DeactivateInternalAsync(entry, cancellationToken);
            }

            return ToDto(entry);
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task<bool> UninstallAsync(string pluginId, CancellationToken cancellationToken = default)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            if (!_plugins.TryRemove(pluginId, out var entry))
                return false;

            await DeactivateInternalAsync(entry, cancellationToken);

            if (Directory.Exists(entry.Directory))
                Directory.Delete(entry.Directory, recursive: true);

            return true;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public IReadOnlyList<InstalledPluginDto> GetAllPlugins() =>
        _plugins.Values.OrderBy(p => p.Manifest.Id, StringComparer.OrdinalIgnoreCase).Select(ToDto).ToArray();

    public IReadOnlyList<RuntimePluginDto> GetRuntimeManifest() =>
        _plugins.Values
            .Where(p => p.State.Enabled)
            .OrderBy(p => p.Manifest.Id, StringComparer.OrdinalIgnoreCase)
            .Select(p =>
            {
                var id = p.Manifest.Id;
                var ver = p.Manifest.Version;
                var entryUrl = p.Manifest.Frontend is { Entry.Length: > 0 } fe
                    ? $"/plugins/{Uri.EscapeDataString(id)}/{Uri.EscapeDataString(ver)}/{fe.Entry.TrimStart('/')}"
                    : null;
                var styleUrls = p.Manifest.Frontend?.Styles
                    .Select(s => $"/plugins/{Uri.EscapeDataString(id)}/{Uri.EscapeDataString(ver)}/{s.TrimStart('/')}")
                    .ToArray() ?? [];

                return new RuntimePluginDto(
                    id,
                    p.Manifest.Name,
                    ver,
                    entryUrl,
                    styleUrls,
                    p.Manifest.Permissions,
                    p.Manifest.Ui);
            })
            .ToArray();

    public string? TryResolveFrontendAsset(string pluginId, string version, string relativePath)
    {
        if (!_plugins.TryGetValue(pluginId, out var entry) || !entry.State.Enabled)
            return null;

        if (!string.Equals(entry.Manifest.Version, version, StringComparison.Ordinal))
            return null;

        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Contains("..", StringComparison.Ordinal))
            return null;

        var frontendRoot = Path.GetFullPath(Path.Combine(entry.Directory, "frontend"));
        var candidate = Path.GetFullPath(Path.Combine(entry.Directory, normalized));

        if (!candidate.StartsWith(frontendRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;

        return File.Exists(candidate) ? candidate : null;
    }

    private async Task ActivateInternalAsync(LoadedPluginEntry entry, CancellationToken cancellationToken)
    {
        var manifest = entry.Manifest;
        Permissions.RegisterPluginPermissions(manifest.Id, manifest.Permissions);

        if (manifest.Backend is { Assembly.Length: > 0, EntryType.Length: > 0 } backend)
        {
            var dllPath = Path.GetFullPath(Path.Combine(entry.Directory, backend.Assembly));
            if (!dllPath.StartsWith(Path.GetFullPath(entry.Directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                !File.Exists(dllPath))
            {
                throw new DomainValidationException($"Plugin backend assembly not found: {backend.Assembly}");
            }

            var alc = new PluginLoadContext(manifest.Id, dllPath);
            using var dllStream = new MemoryStream(await File.ReadAllBytesAsync(dllPath, cancellationToken));
            var assembly = alc.LoadFromStream(dllStream);
            var pluginType = assembly.GetType(backend.EntryType, throwOnError: true)!;

            if (Activator.CreateInstance(pluginType) is not IAxiaPlugin pluginInstance)
                throw new DomainValidationException($"Entry type '{backend.EntryType}' does not implement IAxiaPlugin.");

            var storage = new PluginStorage(Path.Combine(_pluginsRoot, ".data", manifest.Id));
            var hostContext = new PluginHostContext(manifest.Id, manifest.Capabilities, storage, _httpContextAccessor);

            var services = new ServiceCollection();
            services.AddSingleton(hostContext);
            services.AddSingleton<IPluginHostContext>(hostContext);
            pluginInstance.ConfigureServices(services, hostContext);
            var provider = services.BuildServiceProvider();

            var userHooks = provider.GetServices<IUserMutationHook>().ToArray();
            _hookRegistry.RegisterUserMutationHooks(manifest.Id, userHooks);

            _endpointDataSource.RegisterPluginEndpoints(manifest.Id, pluginInstance.MapEndpoints, provider);

            await pluginInstance.OnActivateAsync(cancellationToken);

            entry.LoadContext = alc;
            entry.Services = provider;
            entry.Instance = pluginInstance;
        }

        _logger.LogInformation("Plugin {PluginId} v{Version} activated.", manifest.Id, manifest.Version);
    }

    private async Task DeactivateInternalAsync(LoadedPluginEntry entry, CancellationToken cancellationToken)
    {
        var id = entry.Manifest.Id;

        _endpointDataSource.UnregisterPluginEndpoints(id);
        _hookRegistry.UnregisterPlugin(id);
        Permissions.UnregisterPluginPermissions(id);

        if (entry.Instance is not null)
        {
            try
            {
                await entry.Instance.OnDeactivateAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error during OnDeactivateAsync for plugin {PluginId}.", id);
            }
            entry.Instance = null;
        }

        if (entry.Services is not null)
        {
            await entry.Services.DisposeAsync();
            entry.Services = null;
        }

        if (entry.LoadContext is not null)
        {
            entry.LoadContext.Unload();
            entry.LoadContext = null;
        }

        _logger.LogInformation("Plugin {PluginId} deactivated.", id);
    }

    private async Task SeedBuiltInModulesIfNeededAsync(CancellationToken cancellationToken)
    {
        var marker = Path.Combine(_pluginsRoot, ".builtin-seeded");
        if (File.Exists(marker))
            return;

        var builtInRoot = Path.Combine(AppContext.BaseDirectory, "builtin-plugins");
        if (!Directory.Exists(builtInRoot))
            return;

        Directory.CreateDirectory(_pluginsRoot);
        foreach (var sourceDir in Directory.EnumerateDirectories(builtInRoot))
        {
            var manifestPath = Path.Combine(sourceDir, "manifest.json");
            if (!File.Exists(manifestPath))
                continue;

            var pluginId = Path.GetFileName(sourceDir);
            var targetDir = Path.Combine(_pluginsRoot, pluginId);
            if (Directory.Exists(targetDir))
                continue;

            CopyDirectory(sourceDir, targetDir);
            var sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                await File.ReadAllBytesAsync(manifestPath, cancellationToken))).ToLowerInvariant();
            await WriteStateAsync(targetDir, new PluginStateRecord
            {
                Enabled = true,
                PackageSha256 = sha,
                InstalledAtUtc = DateTimeOffset.UtcNow,
                InstalledBy = "system"
            }, cancellationToken);
        }

        await File.WriteAllTextAsync(marker, DateTimeOffset.UtcNow.ToString("O"), cancellationToken);
    }

    private static void CopyDirectory(string sourceDir, string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        foreach (var file in Directory.EnumerateFiles(sourceDir))
            File.Copy(file, Path.Combine(targetDir, Path.GetFileName(file)), overwrite: true);
        foreach (var subDir in Directory.EnumerateDirectories(sourceDir))
            CopyDirectory(subDir, Path.Combine(targetDir, Path.GetFileName(subDir)));
    }

    private static async Task<PluginStateRecord> ReadStateAsync(string pluginDir, CancellationToken ct)
    {
        var path = Path.Combine(pluginDir, ".state.json");
        if (!File.Exists(path))
            return new PluginStateRecord();

        return JsonSerializer.Deserialize<PluginStateRecord>(await File.ReadAllTextAsync(path, ct), JsonOptions)
            ?? new PluginStateRecord();
    }

    private static async Task WriteStateAsync(string pluginDir, PluginStateRecord state, CancellationToken ct)
    {
        var path = Path.Combine(pluginDir, ".state.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(state, JsonOptions), ct);
    }

    private static InstalledPluginDto ToDto(LoadedPluginEntry entry) =>
        new(
            entry.Manifest.Id,
            entry.Manifest.Name,
            entry.Manifest.Version,
            entry.Manifest.Author,
            entry.Manifest.Description,
            entry.State.Enabled,
            entry.Instance is not null || entry.Manifest.Backend is null,
            entry.State.PackageSha256,
            entry.State.InstalledAtUtc,
            entry.Manifest.Permissions,
            entry.Manifest.Capabilities,
            entry.Manifest.Ui);
}
