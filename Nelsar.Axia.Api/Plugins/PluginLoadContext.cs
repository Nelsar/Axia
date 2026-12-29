using System.Reflection;
using System.Runtime.Loader;

namespace Nelsar.Axia.Api.Plugins;

/// <summary>
/// Collectible <see cref="AssemblyLoadContext"/> isolating a plugin's assembly graph while sharing
/// host contracts and SDK assemblies so types match across the boundary.
/// </summary>
internal sealed class PluginLoadContext : AssemblyLoadContext
{
    private static readonly HashSet<string> SharedAssemblyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Nelsar.Axia.Contracts",
        "Nelsar.Axia.PluginSdk",
    };

    private readonly AssemblyDependencyResolver _resolver;

    public PluginLoadContext(string pluginId, string pluginAssemblyPath)
        : base(name: $"plugin:{pluginId}", isCollectible: true)
    {
        _resolver = new AssemblyDependencyResolver(pluginAssemblyPath);
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (assemblyName.Name is not null &&
            (SharedAssemblyNames.Contains(assemblyName.Name) ||
             assemblyName.Name.StartsWith("Microsoft.AspNetCore.", StringComparison.OrdinalIgnoreCase) ||
             assemblyName.Name.StartsWith("Microsoft.Extensions.", StringComparison.OrdinalIgnoreCase)))
        {
            // Defer to the default host ALC so host and plugin share exact contract types.
            return null;
        }

        var assemblyPath = _resolver.ResolveAssemblyToPath(assemblyName);
        return assemblyPath is not null ? LoadFromAssemblyPath(assemblyPath) : null;
    }
}
