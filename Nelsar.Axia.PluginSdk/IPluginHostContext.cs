using Nelsar.Axia.Contracts.Modules;

namespace Nelsar.Axia.PluginSdk;

/// <summary>
/// Capability-scoped bridge exposing host application modules and isolated plugin storage.
/// </summary>
public interface IPluginHostContext
{
    string PluginId { get; }
    IReadOnlySet<string> Capabilities { get; }

    /// <summary>
    /// Resolves a host module or capability-scoped service if permitted by the plugin's declared capabilities.
    /// </summary>
    TModule GetModule<TModule>() where TModule : class;

    /// <summary>Isolated key-value storage scoped to this plugin.</summary>
    IPluginStorage Storage { get; }
}

/// <summary>
/// Key-value storage isolated per plugin ID.
/// </summary>
public interface IPluginStorage
{
    Task<string?> GetAsync(string key, CancellationToken cancellationToken = default);
    Task SetAsync(string key, string value, CancellationToken cancellationToken = default);
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ListKeysAsync(string? prefix = null, CancellationToken cancellationToken = default);
}
