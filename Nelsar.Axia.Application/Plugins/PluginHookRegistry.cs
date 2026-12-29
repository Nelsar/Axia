using System.Collections.Concurrent;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Application.Plugins;

internal sealed class PluginHookRegistry : IPluginHookRegistry
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<IUserMutationHook>> _userHooks =
        new(StringComparer.OrdinalIgnoreCase);

    public void RegisterUserMutationHooks(string pluginId, IReadOnlyList<IUserMutationHook> hooks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginId);
        if (hooks.Count == 0)
        {
            _userHooks.TryRemove(pluginId, out _);
            return;
        }

        _userHooks[pluginId] = hooks;
    }

    public void UnregisterPlugin(string pluginId)
    {
        if (!string.IsNullOrWhiteSpace(pluginId))
            _userHooks.TryRemove(pluginId, out _);
    }

    public IReadOnlyList<IUserMutationHook> GetUserMutationHooks() =>
        _userHooks.IsEmpty ? [] : _userHooks.Values.SelectMany(h => h).ToArray();
}
