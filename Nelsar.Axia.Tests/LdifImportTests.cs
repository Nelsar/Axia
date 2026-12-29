using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nelsar.Axia.Api.Plugins;
using Nelsar.Axia.Application.Plugins;
using Nelsar.Axia.Domain.Authorization;
using Nelsar.Axia.Infrastructure.Identity.Ldif;

namespace Nelsar.Axia.Tests;

[Collection("DynamicPermissions")]
public class LdifImportTests : IDisposable
{
    private readonly string _pluginsRoot = Path.Combine(Path.GetTempPath(), $"axia-ldif-plugins-{Guid.NewGuid():N}");

    public void Dispose()
    {
        Permissions.UnregisterPluginPermissions("axia.ldif-import");
        if (Directory.Exists(_pluginsRoot))
        {
            try { Directory.Delete(_pluginsRoot, recursive: true); }
            catch (UnauthorizedAccessException) { }
        }
    }

    [Fact]
    public void LdifParser_ParsesFoldedBase64AndChangeTypes()
    {
        var b64Cn = Convert.ToBase64String(Encoding.UTF8.GetBytes("Айгерим Админ"));
        var ldif = $"""
            version: 1
            # Comment line
            dn: uid=aigerim,ou=people,
             dc=example,dc=org
            objectClass: inetOrgPerson
            cn:: {b64Cn}
            mail: aigerim@example.org

            dn: uid=aigerim,ou=people,dc=example,dc=org
            changetype: modify
            replace: mail
            mail: aigerim.new@example.org
            -
            add: description
            description: Updated
            -

            dn: uid=old.user,ou=people,dc=example,dc=org
            changetype: delete
            """;

        var records = LdifParser.Parse(ldif);

        Assert.Equal(3, records.Count);

        Assert.Equal("uid=aigerim,ou=people,dc=example,dc=org", records[0].Dn);
        Assert.Equal(LdifOperationType.Add, records[0].Operation);
        Assert.Equal("Айгерим Админ", records[0].Attributes.Single(a => a.Name == "cn").TextValue);

        Assert.Equal(LdifOperationType.Modify, records[1].Operation);
        Assert.Equal(2, records[1].Modifications.Count);
        Assert.Equal(LdifModifyAction.Replace, records[1].Modifications[0].Action);
        Assert.Equal(LdifModifyAction.Add, records[1].Modifications[1].Action);

        Assert.Equal(LdifOperationType.Delete, records[2].Operation);
    }

    [Fact]
    public async Task BuiltInLdifModule_SeedsByDefault_CanBeDisabledAndUninstalled_AndDoesNotReSeed()
    {
        var hookRegistry = new PluginHookRegistry();
        var endpointDataSource = new DynamicPluginEndpointDataSource();
        var options = Options.Create(new PluginsOptions
        {
            Enabled = true,
            Directory = _pluginsRoot,
            SeedBuiltInModules = true,
            RequireSignature = true
        });

        var manager = new PluginManager(
            options,
            new StubWebHostEnvironment(_pluginsRoot),
            new HttpContextAccessor(),
            hookRegistry,
            endpointDataSource,
            NullLogger<PluginManager>.Instance);

        await manager.LoadAllAsync();

        var all = manager.GetAllPlugins();
        var ldifPlugin = Assert.Single(all, p => p.Id == "axia.ldif-import");
        Assert.True(ldifPlugin.Enabled);
        Assert.True(ldifPlugin.Loaded);
        Assert.True(Permissions.IsKnown("mod.axia.ldif-import.execute"));
        Assert.Single(endpointDataSource.Endpoints);
        Assert.NotNull(manager.TryResolveFrontendAsset("axia.ldif-import", "1.0.0", "frontend/index.js"));

        // Can be disabled
        var disabled = await manager.DisableAsync("axia.ldif-import");
        Assert.NotNull(disabled);
        Assert.False(disabled.Enabled);
        Assert.Empty(endpointDataSource.Endpoints);
        Assert.False(Permissions.IsKnown("mod.axia.ldif-import.execute"));

        // Can be uninstalled/deleted
        Assert.True(await manager.UninstallAsync("axia.ldif-import"));
        Assert.Empty(manager.GetAllPlugins());

        // Subsequent startup does not re-seed a module the admin uninstalled
        await manager.LoadAllAsync();
        Assert.Empty(manager.GetAllPlugins());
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
