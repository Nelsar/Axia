using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Nelsar.Axia.Api.Plugins;
using Nelsar.Axia.Application.Configuration;
using Nelsar.Axia.Contracts.Abstractions;
using Nelsar.Axia.Domain.Authorization;

namespace Nelsar.Axia.Tests;

[Collection("DynamicPermissions")]
public class PluginsControllerIntegrationTests : IDisposable
{
    private readonly string _tempPluginsDir = Path.Combine(Path.GetTempPath(), $"axia-int-plugins-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_tempPluginsDir))
            Directory.Delete(_tempPluginsDir, recursive: true);
    }

    [Fact]
    public async Task Endpoints_ReturnUnauthorized_WithoutToken()
    {
        using var factory = CreateFactory();
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/plugins")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/v1/plugins/runtime-manifest")).StatusCode);
    }

    [Fact]
    public async Task GetAll_ReturnsForbidden_WithoutPluginsManage_WhileRuntimeManifestIsAllowed()
    {
        using var factory = CreateFactory(services =>
        {
            services.RemoveAll(typeof(IPermissionResolver));
            services.AddSingleton<IPermissionResolver>(new FixedPermissionResolver(Permissions.UsersRead));
        });

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestAuth.GenerateToken(UserRoles.User));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/plugins")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plugins/runtime-manifest")).StatusCode);
    }

    [Fact]
    public async Task GetAll_ReturnsOk_WithPluginsManage()
    {
        using var factory = CreateFactory();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestAuth.GenerateToken(UserRoles.Admin));

        var response = await client.GetAsync("/api/v1/plugins");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task MultiplePermissions_GrantOnlyMatchingPluginActions_AndDenyOthers()
    {
        using var factory = CreateFactory(services =>
        {
            services.RemoveAll(typeof(IPermissionResolver));
            services.AddSingleton<IPermissionResolver>(
                new FixedPermissionResolver(Permissions.UsersRead, "mod.sample.hr-notes.view"));
        });

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestAuth.GenerateToken(UserRoles.UserEditor));

        // Allowed: runtime manifest (authenticated) and roles/me permissions
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/plugins/runtime-manifest")).StatusCode);
        // Denied: lacks plugins.manage
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/v1/plugins")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/v1/plugins/demo/enable", null)).StatusCode);
    }

    [Fact]
    public async Task Install_ReturnsForbidden_WhenAllowHotUploadIsFalse()
    {
        using var factory = CreateFactory(allowHotUpload: false);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestAuth.GenerateToken(UserRoles.Admin));

        using var form = BuildPackageForm("""{"id":"demo","name":"Demo","version":"1.0.0"}""");
        var response = await client.PostAsync("/api/v1/plugins/install", form);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private ApiTestFactory CreateFactory(Action<IServiceCollection>? extra = null, bool allowHotUpload = false) =>
        new(services =>
        {
            services.RemoveAll(typeof(IOptions<PluginsOptions>));
            services.AddSingleton(Options.Create(new PluginsOptions
            {
                Enabled = true,
                Directory = _tempPluginsDir,
                AllowHotUpload = allowHotUpload,
                RequireSignature = false
            }));
            extra?.Invoke(services);
        });

    private static MultipartFormDataContent BuildPackageForm(string manifestJson)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry("manifest.json");
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(manifestJson);
        }

        var form = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(ms.ToArray());
        form.Add(bytes, "package", "demo-1.0.0.axia-pkg");
        return form;
    }
}
