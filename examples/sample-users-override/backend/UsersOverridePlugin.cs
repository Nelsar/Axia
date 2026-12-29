using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Nelsar.Axia.Contracts.Modules;
using Nelsar.Axia.PluginSdk;

namespace SampleUsersOverride;

public sealed class UsersOverridePlugin : IAxiaPlugin
{
    public void ConfigureServices(IServiceCollection services, IPluginHostContext host)
    {
    }

    public void MapEndpoints(IPluginEndpointBuilder endpoints)
    {
        endpoints.MapGet("/summary", async (ctx, ct) =>
        {
            await ctx.RequirePermissionAsync("mod.sample.users-compact.view", ct);
            var host = ctx.Services.GetRequiredService<IPluginHostContext>();
            var users = host.GetModule<IUsersModule>();
            var page = await users.SearchAsync(null, 5, null, ct);
            return Results.Ok(new
            {
                sampleCount = page.Items.Count(),
                hasMore = page.HasMore,
                items = page.Items.Select(u => new { u.Id, u.Name, u.Email, u.Role })
            });
        });
    }
}
