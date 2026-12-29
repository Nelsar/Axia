using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Nelsar.Axia.PluginSdk;

namespace SampleHrPlugin;

public sealed class HrNotesPlugin : IAxiaPlugin
{
    public void ConfigureServices(IServiceCollection services, IPluginHostContext host)
    {
        services.AddSingleton<IUserMutationHook>(new HrUserMutationHook(host.Storage));
    }

    public void MapEndpoints(IPluginEndpointBuilder endpoints)
    {
        endpoints.MapGet("/notes", async (ctx, ct) =>
        {
            await ctx.RequirePermissionAsync("mod.sample.hr-notes.view", ct);
            var host = ctx.Services.GetRequiredService<IPluginHostContext>();
            var keys = await host.Storage.ListKeysAsync("emp.", ct);
            var items = new List<object>();

            foreach (var key in keys)
            {
                var raw = await host.Storage.GetAsync(key, ct);
                if (raw is not null)
                    items.Add(JsonSerializer.Deserialize<JsonElement>(raw));
            }

            return Results.Ok(items);
        });
    }
}

internal sealed class HrUserMutationHook : IUserMutationHook
{
    private readonly IPluginStorage _storage;

    public HrUserMutationHook(IPluginStorage storage)
    {
        _storage = storage;
    }

    public Task OnAfterCreateAsync(UserCreatedHookContext context, CancellationToken cancellationToken = default) =>
        SaveEmployeeIdAsync(context.User.Id, context.User.Name, context.ExtraAttributes, cancellationToken);

    public Task OnAfterUpdateAsync(UserUpdatedHookContext context, CancellationToken cancellationToken = default) =>
        SaveEmployeeIdAsync(context.User.Id, context.User.Name, context.ExtraAttributes, cancellationToken);

    private async Task SaveEmployeeIdAsync(
        Guid userId,
        string name,
        IReadOnlyDictionary<string, string?> extraAttributes,
        CancellationToken ct)
    {
        if (!extraAttributes.TryGetValue("employeeID", out var empId) || string.IsNullOrWhiteSpace(empId))
            return;

        var payload = JsonSerializer.Serialize(new
        {
            userId,
            name,
            employeeID = empId.Trim(),
            updatedAtUtc = DateTimeOffset.UtcNow
        });

        await _storage.SetAsync($"emp.{userId:N}", payload, ct);
    }
}
