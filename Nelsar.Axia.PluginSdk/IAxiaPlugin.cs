using Microsoft.Extensions.DependencyInjection;

namespace Nelsar.Axia.PluginSdk;

/// <summary>
/// Entry point implemented by a backend plugin assembly.
/// </summary>
public interface IAxiaPlugin
{
    /// <summary>Registers plugin-owned services and hooks into the plugin's isolated DI container.</summary>
    void ConfigureServices(IServiceCollection services, IPluginHostContext host);

    /// <summary>Maps HTTP endpoints exposed under <c>/api/v1/plugins/{pluginId}/...</c>.</summary>
    void MapEndpoints(IPluginEndpointBuilder endpoints);

    /// <summary>Called once after the plugin is loaded and enabled.</summary>
    Task OnActivateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    /// <summary>Called before the plugin is disabled or unloaded.</summary>
    Task OnDeactivateAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
}
