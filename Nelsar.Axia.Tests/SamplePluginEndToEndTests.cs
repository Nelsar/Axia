using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nelsar.Axia.Api.Plugins;
using Nelsar.Axia.Application.Plugins;
using Nelsar.Axia.Domain.Authorization;

namespace Nelsar.Axia.Tests;

[Collection("DynamicPermissions")]
public class SamplePluginEndToEndTests : IDisposable
{
    private readonly string _pluginsRoot = Path.Combine(Path.GetTempPath(), $"axia-e2e-plugins-{Guid.NewGuid():N}");

    public void Dispose()
    {
        Permissions.UnregisterPluginPermissions("sample.hr-notes");
        if (Directory.Exists(_pluginsRoot))
        {
            try
            {
                Directory.Delete(_pluginsRoot, recursive: true);
            }
            catch (UnauthorizedAccessException)
            {
                // Collectible ALC unloads asynchronously on GC; ignore locked DLL on temp cleanup.
            }
        }
    }

    [Fact]
    public async Task SampleHrPlugin_HotInstalls_ActivatesHooksAndEndpoints_AndHotUnloads()
    {
        var repoRoot = FindRepoRoot();
        var exampleDir = Path.Combine(repoRoot, "examples", "sample-hr-plugin");
        var dllPath = Path.Combine(exampleDir, "backend", "bin", "Debug", "net10.0", "SampleHrPlugin.dll");
        if (!File.Exists(dllPath))
            dllPath = Path.Combine(exampleDir, "backend", "bin", "Release", "net10.0", "SampleHrPlugin.dll");

        Assert.True(File.Exists(dllPath), $"Build SampleHrPlugin.csproj first (expected {dllPath}).");

        var manifestBytes = File.ReadAllBytes(Path.Combine(exampleDir, "manifest.json"));
        var frontendJsBytes = File.ReadAllBytes(Path.Combine(exampleDir, "frontend", "index.js"));
        var dllBytes = File.ReadAllBytes(dllPath);

        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pubKey = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());
        var sig = Convert.ToBase64String(ecdsa.SignData(manifestBytes, HashAlgorithmName.SHA256));

        using var pkgStream = new MemoryStream();
        using (var zip = new ZipArchive(pkgStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            AddEntry(zip, "manifest.json", manifestBytes);
            AddEntry(zip, "manifest.sig", Encoding.UTF8.GetBytes(sig));
            AddEntry(zip, "backend/SampleHrPlugin.dll", dllBytes);
            AddEntry(zip, "frontend/index.js", frontendJsBytes);
        }
        pkgStream.Position = 0;

        var hookRegistry = new PluginHookRegistry();
        var endpointDataSource = new DynamicPluginEndpointDataSource();
        var options = Options.Create(new PluginsOptions
        {
            Enabled = true,
            Directory = _pluginsRoot,
            AllowHotUpload = true,
            RequireSignature = true,
            TrustedPublicKeys = [pubKey]
        });

        var manager = new PluginManager(
            options,
            new StubWebHostEnvironment(_pluginsRoot),
            new HttpContextAccessor(),
            hookRegistry,
            endpointDataSource,
            NullLogger<PluginManager>.Instance);

        var installed = await manager.InstallPackageAsync(pkgStream, "cn=admin,dc=example,dc=com");

        Assert.Equal("sample.hr-notes", installed.Id);
        Assert.True(installed.Enabled);
        Assert.True(installed.Loaded);
        Assert.True(Permissions.IsKnown("mod.sample.hr-notes.view"));
        Assert.Single(hookRegistry.GetUserMutationHooks());
        Assert.Single(endpointDataSource.Endpoints);
        Assert.NotNull(manager.TryResolveFrontendAsset("sample.hr-notes", "1.0.0", "frontend/index.js"));

        var runtime = Assert.Single(manager.GetRuntimeManifest());
        Assert.Equal("/plugins/sample.hr-notes/1.0.0/frontend/index.js", runtime.EntryUrl);

        // Hot-disable and hot-uninstall
        var disabled = await manager.DisableAsync("sample.hr-notes");
        Assert.NotNull(disabled);
        Assert.False(disabled.Enabled);
        Assert.Empty(endpointDataSource.Endpoints);
        Assert.Empty(hookRegistry.GetUserMutationHooks());
        Assert.False(Permissions.IsKnown("mod.sample.hr-notes.view"));

        Assert.True(await manager.UninstallAsync("sample.hr-notes"));
        Assert.Empty(manager.GetAllPlugins());
    }

    private static void AddEntry(ZipArchive zip, string name, byte[] content)
    {
        var entry = zip.CreateEntry(name);
        using var stream = entry.Open();
        stream.Write(content);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Nelsar.Axia.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private sealed class StubWebHostEnvironment(string rootPath) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "Nelsar.Axia.Tests";
        public string WebRootPath { get; set; } = rootPath;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = rootPath;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
