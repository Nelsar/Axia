using Nelsar.Axia.Domain.Authorization;
using Nelsar.Axia.Domain.Entities;
using Nelsar.Axia.Domain.Exceptions;

namespace Nelsar.Axia.Tests;

[Collection("DynamicPermissions")]
public class PluginPermissionsTests : IDisposable
{
    private const string PluginId = "test-plugin";
    private const string CustomPermission = "mod.test-plugin.sync";

    public void Dispose()
    {
        Permissions.UnregisterPluginPermissions(PluginId);
    }

    [Fact]
    public void BuiltInCatalogue_IncludesPluginsManage()
    {
        Assert.Contains(Permissions.PluginsManage, Permissions.All);
        Assert.True(Permissions.IsKnown(Permissions.PluginsManage));
    }

    [Fact]
    public void RegisterPluginPermissions_ExposesPrefixedPermissions_AndIgnoresUnprefixedOnes()
    {
        Permissions.RegisterPluginPermissions(PluginId, [CustomPermission, "users.create", "mod.other.view"]);

        Assert.True(Permissions.IsKnown(CustomPermission));
        Assert.Contains(CustomPermission, Permissions.GetAll());
        Assert.False(Permissions.IsKnown("mod.other.view"));

        var grant = RolePermission.Grant("UserManager", CustomPermission);
        Assert.Equal(CustomPermission, grant.Permission);
    }

    [Fact]
    public void UnregisterPluginPermissions_RemovesPluginPermissionsFromCatalogue()
    {
        Permissions.RegisterPluginPermissions(PluginId, [CustomPermission]);
        Assert.True(Permissions.IsKnown(CustomPermission));

        Permissions.UnregisterPluginPermissions(PluginId);

        Assert.False(Permissions.IsKnown(CustomPermission));
        Assert.DoesNotContain(CustomPermission, Permissions.GetAll());
        Assert.Throws<DomainValidationException>(() => RolePermission.Grant("UserManager", CustomPermission));
    }
}
