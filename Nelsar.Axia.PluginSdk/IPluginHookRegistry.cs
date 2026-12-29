namespace Nelsar.Axia.PluginSdk;

/// <summary>
/// Thread-safe registry of active plugin hooks, keyed by plugin ID so hot-disable/unload
/// removes a plugin's hooks immediately.
/// </summary>
public interface IPluginHookRegistry
{
    void RegisterUserMutationHooks(string pluginId, IReadOnlyList<IUserMutationHook> hooks);
    void UnregisterPlugin(string pluginId);
    IReadOnlyList<IUserMutationHook> GetUserMutationHooks();
}
