using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nelsar.Axia.Api.Plugins;
using Nelsar.Axia.Contracts.Abstractions;
using Nelsar.Axia.Domain.Authorization;

namespace Nelsar.Axia.Api.Controllers;

/// <summary>
/// Runtime module management: listing, hot-installing <c>.axia-pkg</c> archives,
/// enabling/disabling, and serving frontend plugin bundles.
/// </summary>
[ApiController]
[Route("api/v1/plugins")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PluginsController : ControllerBase
{
    private readonly PluginManager _plugins;
    private readonly ICurrentUser _currentUser;

    public PluginsController(PluginManager plugins, ICurrentUser currentUser)
    {
        _plugins = plugins;
        _currentUser = currentUser;
    }

    /// <summary>Active UI plugins, routes, overrides, and bundle URLs for the current session.</summary>
    [HttpGet("runtime-manifest")]
    [Authorize]
    [ProducesResponseType(typeof(IReadOnlyList<RuntimePluginDto>), StatusCodes.Status200OK)]
    public IActionResult GetRuntimeManifest() => Ok(_plugins.GetRuntimeManifest());

    /// <summary>All installed modules and their lifecycle state.</summary>
    [HttpGet]
    [Authorize(Policy = Permissions.PluginsManage)]
    [ProducesResponseType(typeof(IReadOnlyList<InstalledPluginDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult GetAll() => Ok(_plugins.GetAllPlugins());

    /// <summary>Hot-installs or upgrades a <c>.axia-pkg</c> module archive.</summary>
    [HttpPost("install")]
    [Authorize(Policy = Permissions.PluginsManage)]
    [ProducesResponseType(typeof(InstalledPluginDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Install(IFormFile? package, CancellationToken cancellationToken)
    {
        if (package is null || package.Length == 0)
            return BadRequest(new { message = "Package file is required." });

        await using var stream = package.OpenReadStream();
        var actor = _currentUser.DistinguishedName ?? "unknown";
        var installed = await _plugins.InstallPackageAsync(stream, actor, cancellationToken);
        return Ok(installed);
    }

    [HttpPost("{pluginId}/enable")]
    [Authorize(Policy = Permissions.PluginsManage)]
    [ProducesResponseType(typeof(InstalledPluginDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Enable(string pluginId, CancellationToken cancellationToken)
    {
        var updated = await _plugins.EnableAsync(pluginId, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpPost("{pluginId}/disable")]
    [Authorize(Policy = Permissions.PluginsManage)]
    [ProducesResponseType(typeof(InstalledPluginDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Disable(string pluginId, CancellationToken cancellationToken)
    {
        var updated = await _plugins.DisableAsync(pluginId, cancellationToken);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{pluginId}")]
    [Authorize(Policy = Permissions.PluginsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Uninstall(string pluginId, CancellationToken cancellationToken)
    {
        var removed = await _plugins.UninstallAsync(pluginId, cancellationToken);
        return removed ? NoContent() : NotFound();
    }

    /// <summary>Serves a static JS/CSS asset from an enabled plugin's <c>frontend/</c> folder.</summary>
    [HttpGet("/plugins/{pluginId}/{version}/{*assetPath}")]
    [AllowAnonymous]
    public IActionResult GetFrontendAsset(string pluginId, string version, string assetPath)
    {
        var resolved = _plugins.TryResolveFrontendAsset(pluginId, version, assetPath);
        if (resolved is null)
            return NotFound();

        var contentType = Path.GetExtension(resolved).ToLowerInvariant() switch
        {
            ".js" or ".mjs" => "application/javascript; charset=utf-8",
            ".css" => "text/css; charset=utf-8",
            ".json" => "application/json; charset=utf-8",
            _ => "application/octet-stream"
        };

        return PhysicalFile(resolved, contentType);
    }
}
