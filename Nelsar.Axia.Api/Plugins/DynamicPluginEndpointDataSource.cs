using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Primitives;
using Nelsar.Axia.Contracts.Abstractions;
using Nelsar.Axia.Contracts.Exceptions;
using Nelsar.Axia.PluginSdk;

namespace Nelsar.Axia.Api.Plugins;

/// <summary>
/// Dynamic ASP.NET Core <see cref="EndpointDataSource"/> that adds and removes plugin HTTP
/// endpoints at runtime without restarting the host.
/// </summary>
public sealed class DynamicPluginEndpointDataSource : EndpointDataSource
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<Endpoint>> _endpointsByPlugin =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly object _changeLock = new();
    private CancellationTokenSource _cts = new();

    public override IReadOnlyList<Endpoint> Endpoints =>
        _endpointsByPlugin.IsEmpty ? [] : _endpointsByPlugin.Values.SelectMany(e => e).ToArray();

    public override IChangeToken GetChangeToken() => new CancellationChangeToken(_cts.Token);

    internal void RegisterPluginEndpoints(string pluginId, Action<IPluginEndpointBuilder> configure, IServiceProvider pluginServices)
    {
        var builder = new PluginEndpointBuilder(pluginId, pluginServices);
        configure(builder);
        _endpointsByPlugin[pluginId] = builder.Build();
        NotifyChanged();
    }

    internal void UnregisterPluginEndpoints(string pluginId)
    {
        if (_endpointsByPlugin.TryRemove(pluginId, out _))
            NotifyChanged();
    }

    private void NotifyChanged()
    {
        CancellationTokenSource old;
        lock (_changeLock)
        {
            old = _cts;
            _cts = new CancellationTokenSource();
        }
        old.Cancel();
        old.Dispose();
    }

    private sealed class PluginEndpointBuilder : IPluginEndpointBuilder
    {
        private readonly string _pluginId;
        private readonly IServiceProvider _pluginServices;
        private readonly List<Endpoint> _endpoints = [];

        public PluginEndpointBuilder(string pluginId, IServiceProvider pluginServices)
        {
            _pluginId = pluginId;
            _pluginServices = pluginServices;
        }

        public void MapGet(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler) =>
            Add(HttpMethods.Get, pattern, handler);

        public void MapPost(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler) =>
            Add(HttpMethods.Post, pattern, handler);

        public void MapPut(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler) =>
            Add(HttpMethods.Put, pattern, handler);

        public void MapDelete(string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler) =>
            Add(HttpMethods.Delete, pattern, handler);

        public IReadOnlyList<Endpoint> Build() => _endpoints.ToArray();

        private void Add(string method, string pattern, Func<IPluginRequestContext, CancellationToken, Task<IResult>> handler)
        {
            var trimmed = pattern.TrimStart('/');
            var routePattern = RoutePatternFactory.Parse($"/api/v1/plugins/{_pluginId}/{trimmed}");

            RequestDelegate requestDelegate = async httpContext =>
            {
                var ctx = new PluginRequestContext(httpContext, _pluginServices);
                var result = await handler(ctx, httpContext.RequestAborted);
                await result.ExecuteAsync(httpContext);
            };

            var builder = new RouteEndpointBuilder(requestDelegate, routePattern, order: 0)
            {
                DisplayName = $"Plugin:{_pluginId}:{method} {routePattern.RawText}"
            };
            builder.Metadata.Add(new HttpMethodMetadata([method]));
            builder.Metadata.Add(new AuthorizeAttribute());
            _endpoints.Add(builder.Build());
        }
    }

    private sealed class PluginRequestContext : IPluginRequestContext
    {
        public PluginRequestContext(HttpContext httpContext, IServiceProvider pluginServices)
        {
            HttpContext = httpContext;
            Services = pluginServices;
            CurrentUser = httpContext.RequestServices.GetRequiredService<ICurrentUser>();
        }

        public HttpContext HttpContext { get; }
        public ICurrentUser CurrentUser { get; }
        public IServiceProvider Services { get; }

        public async Task RequirePermissionAsync(string permission, CancellationToken cancellationToken = default)
        {
            var dn = CurrentUser.DistinguishedName;
            if (string.IsNullOrWhiteSpace(dn))
                throw new PermissionDeniedException(permission);

            var resolver = HttpContext.RequestServices.GetRequiredService<IPermissionResolver>();
            var held = await resolver.ResolveAsync(dn, CurrentUser.ProviderId, cancellationToken);
            if (!held.Contains(permission))
                throw new PermissionDeniedException(permission);
        }
    }
}
