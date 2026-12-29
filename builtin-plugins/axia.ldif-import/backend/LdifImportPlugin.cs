using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Nelsar.Axia.Contracts.Modules;
using Nelsar.Axia.PluginSdk;

namespace AxiaLdifImportPlugin;

public sealed class LdifImportPlugin : IAxiaPlugin
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public void ConfigureServices(IServiceCollection services, IPluginHostContext host)
    {
    }

    public void MapEndpoints(IPluginEndpointBuilder endpoints)
    {
        endpoints.MapPost("/import", async (ctx, ct) =>
        {
            await ctx.RequirePermissionAsync("mod.axia.ldif-import.execute", ct);

            var request = await JsonSerializer.DeserializeAsync<LdifImportRequest>(
                ctx.HttpContext.Request.Body, JsonOptions, ct);

            if (request is null || string.IsNullOrWhiteSpace(request.LdifContent))
                return Results.BadRequest(new { message = "LDIF content is required." });

            var host = ctx.Services.GetRequiredService<IPluginHostContext>();
            var ldifModule = host.GetModule<ILdifImportModule>();
            var result = await ldifModule.ImportAsync(request, ct);
            return Results.Ok(result);
        });
    }
}
