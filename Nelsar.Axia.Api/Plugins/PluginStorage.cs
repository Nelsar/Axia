using System.Text.RegularExpressions;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Api.Plugins;

/// <summary>
/// File-backed key-value storage isolated to a single plugin directory.
/// </summary>
internal sealed partial class PluginStorage : IPluginStorage
{
    private readonly string _rootDir;

    [GeneratedRegex("^[a-zA-Z0-9._-]{1,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeKeyPattern();

    public PluginStorage(string pluginDataDir)
    {
        _rootDir = Path.GetFullPath(Path.Combine(pluginDataDir, "storage"));
        Directory.CreateDirectory(_rootDir);
    }

    public async Task<string?> GetAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(key);
        return File.Exists(path) ? await File.ReadAllTextAsync(path, cancellationToken) : null;
    }

    public async Task SetAsync(string key, string value, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(key);
        await File.WriteAllTextAsync(path, value, cancellationToken);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        var path = ResolvePath(key);
        if (File.Exists(path))
            File.Delete(path);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListKeysAsync(string? prefix = null, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_rootDir))
            return Task.FromResult<IReadOnlyList<string>>([]);

        IReadOnlyList<string> keys = Directory.EnumerateFiles(_rootDir, "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(k => k is not null && (string.IsNullOrEmpty(prefix) || k.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            .Cast<string>()
            .OrderBy(k => k, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return Task.FromResult(keys);
    }

    private string ResolvePath(string key)
    {
        if (!SafeKeyPattern().IsMatch(key))
            throw new ArgumentException("Storage key must match ^[a-zA-Z0-9._-]{1,128}$.", nameof(key));

        return Path.Combine(_rootDir, $"{key}.json");
    }
}
