using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Nelsar.Axia.Api.Plugins;
using Nelsar.Axia.Domain.Exceptions;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Tests;

public class PluginHostTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"axia-plugin-tests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void Validator_RejectsZipSlipEntry()
    {
        using var zipStream = BuildZip(("manifest.json", """{"id":"demo","name":"Demo","version":"1.0.0"}"""), ("../evil.txt", "pwned"));

        var options = new PluginsOptions { RequireSignature = false };
        Assert.Throws<DomainValidationException>(() =>
            PluginPackageValidator.ValidateAndExtract(zipStream, Path.Combine(_tempDir, "staging"), options));
    }

    [Fact]
    public void Validator_RejectsProtectedRouteOverride_AndUnprefixedPermission()
    {
        var manifestProtectedRoute = """
            {
              "id": "demo",
              "name": "Demo",
              "version": "1.0.0",
              "ui": { "pageOverrides": ["/login"] }
            }
            """;
        using var zip1 = BuildZip(("manifest.json", manifestProtectedRoute));
        Assert.Throws<DomainValidationException>(() =>
            PluginPackageValidator.ValidateAndExtract(zip1, Path.Combine(_tempDir, "s1"), new PluginsOptions { RequireSignature = false }));

        var manifestBadPerm = """
            {
              "id": "demo",
              "name": "Demo",
              "version": "1.0.0",
              "permissions": ["users.delete"]
            }
            """;
        using var zip2 = BuildZip(("manifest.json", manifestBadPerm));
        Assert.Throws<DomainValidationException>(() =>
            PluginPackageValidator.ValidateAndExtract(zip2, Path.Combine(_tempDir, "s2"), new PluginsOptions { RequireSignature = false }));
    }

    [Fact]
    public void Validator_VerifiesEcdsaSignature_AndRejectsTamperedManifest()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pubKeyBase64 = Convert.ToBase64String(ecdsa.ExportSubjectPublicKeyInfo());

        const string manifestJson = """
            {
              "id": "hr-sync",
              "name": "HR Sync",
              "version": "1.0.0",
              "permissions": ["mod.hr-sync.view"]
            }
            """;
        var signature = Convert.ToBase64String(ecdsa.SignData(Encoding.UTF8.GetBytes(manifestJson), HashAlgorithmName.SHA256));

        var options = new PluginsOptions
        {
            RequireSignature = true,
            TrustedPublicKeys = [pubKeyBase64]
        };

        using var validZip = BuildZip(("manifest.json", manifestJson), ("manifest.sig", signature));
        var result = PluginPackageValidator.ValidateAndExtract(validZip, Path.Combine(_tempDir, "valid"), options);
        Assert.Equal("hr-sync", result.Manifest.Id);
        Assert.False(string.IsNullOrWhiteSpace(result.PackageSha256));

        // Tamper manifest after signing
        var tamperedJson = manifestJson.Replace("HR Sync", "Evil Sync", StringComparison.Ordinal);
        using var tamperedZip = BuildZip(("manifest.json", tamperedJson), ("manifest.sig", signature));
        Assert.Throws<DomainValidationException>(() =>
            PluginPackageValidator.ValidateAndExtract(tamperedZip, Path.Combine(_tempDir, "tampered"), options));
    }

    [Fact]
    public void DynamicEndpointDataSource_HotRegistersAndUnregisters_WithChangeToken()
    {
        var dataSource = new DynamicPluginEndpointDataSource();
        var token1 = dataSource.GetChangeToken();
        Assert.False(token1.HasChanged);
        Assert.Empty(dataSource.Endpoints);

        using var sp = new ServiceCollection().BuildServiceProvider();
        dataSource.RegisterPluginEndpoints("demo", endpoints =>
        {
            endpoints.MapGet("/ping", (_, _) => Task.FromResult(Results.Ok("pong")));
        }, sp);

        Assert.True(token1.HasChanged);
        Assert.Single(dataSource.Endpoints);

        var token2 = dataSource.GetChangeToken();
        Assert.False(token2.HasChanged);

        dataSource.UnregisterPluginEndpoints("demo");
        Assert.True(token2.HasChanged);
        Assert.Empty(dataSource.Endpoints);
    }

    [Fact]
    public async Task PluginStorage_IsolatesKeys_AndRejectsTraversal()
    {
        var storage = new PluginStorage(Path.Combine(_tempDir, "plugin-data"));
        await storage.SetAsync("sync.cursor", "{\"page\":1}");

        Assert.Equal("{\"page\":1}", await storage.GetAsync("sync.cursor"));
        Assert.Equal(["sync.cursor"], await storage.ListKeysAsync("sync."));

        await Assert.ThrowsAsync<ArgumentException>(() => storage.GetAsync("../secret"));

        await storage.DeleteAsync("sync.cursor");
        Assert.Null(await storage.GetAsync("sync.cursor"));
    }

    [Fact]
    public void PluginHookRegistry_RegistersAndUnregistersHooks()
    {
        var registry = new Nelsar.Axia.Application.Plugins.PluginHookRegistry();
        var hook = new DummyUserHook();

        registry.RegisterUserMutationHooks("demo", [hook]);
        Assert.Single(registry.GetUserMutationHooks());

        registry.UnregisterPlugin("demo");
        Assert.Empty(registry.GetUserMutationHooks());
    }

    private sealed class DummyUserHook : IUserMutationHook;

    private static MemoryStream BuildZip(params (string Name, string Content)[] entries)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                var entry = zip.CreateEntry(name);
                using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                writer.Write(content);
            }
        }
        ms.Position = 0;
        return ms;
    }
}
