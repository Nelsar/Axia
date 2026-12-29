using Nelsar.Axia.Contracts.Exceptions;
using Nelsar.Axia.Contracts.Modules;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Api.Plugins;

/// <summary>
/// Capability-enforcing host bridge provided to a single plugin.
/// </summary>
internal sealed class PluginHostContext : IPluginHostContext
{
    private static readonly IReadOnlyDictionary<Type, string> ModuleCapabilityPrefix =
        new Dictionary<Type, string>
        {
            [typeof(IUsersModule)] = "users.",
            [typeof(IGroupsModule)] = "groups.",
            [typeof(IOrganizationalUnitsModule)] = "orgunits.",
            [typeof(IComputersModule)] = "computers.",
            [typeof(IAuditModule)] = "audit.",
            [typeof(ILdifImportModule)] = "directory.ldif.import",
        };

    private readonly IHttpContextAccessor _httpContextAccessor;

    public PluginHostContext(
        string pluginId,
        IEnumerable<string> capabilities,
        IPluginStorage storage,
        IHttpContextAccessor httpContextAccessor)
    {
        PluginId = pluginId;
        Capabilities = capabilities.ToHashSet(StringComparer.OrdinalIgnoreCase);
        Storage = storage;
        _httpContextAccessor = httpContextAccessor;
    }

    public string PluginId { get; }
    public IReadOnlySet<string> Capabilities { get; }
    public IPluginStorage Storage { get; }

    public TModule GetModule<TModule>() where TModule : class
    {
        var moduleType = typeof(TModule);
        if (ModuleCapabilityPrefix.TryGetValue(moduleType, out var prefix))
        {
            if (!Capabilities.Any(c => c.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                throw new PermissionDeniedException($"Plugin '{PluginId}' lacks capability '{prefix}*' for {moduleType.Name}.");
        }
        else if (!Capabilities.Contains("admin.modules"))
        {
            throw new PermissionDeniedException($"Plugin '{PluginId}' is not permitted to access {moduleType.Name}.");
        }

        var httpContext = _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException("Host modules can only be resolved inside an active HTTP request.");

        return httpContext.RequestServices.GetRequiredService<TModule>();
    }
}
