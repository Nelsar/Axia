using Microsoft.AspNetCore.Http;
using Nelsar.Axia.Contracts.Abstractions;

namespace Nelsar.Axia.PluginSdk;

/// <summary>
/// Registers HTTP endpoints for a plugin without exposing the host's root routing internals.
/// </summary>
public interface IPluginEndpointBuilder
{
    void MapGet(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler);
    void MapPost(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler);
    void MapPut(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler);
    void MapDelete(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler);
}

/// <summary>
/// Per-request context passed to plugin endpoint handlers.
/// </summary>
public interface IPluginRequestContext
{
    HttpContext HttpContext { get; }
    ICurrentUser CurrentUser { get; }
    IServiceProvider Services { get; }

    /// <summary>
    /// Verifies that the current caller holds <paramref name="permission"/>; throws if denied.
    /// </summary>
    Task RequirePermissionAsync(string permission, CancellationToken cancellationToken = default);
}
