using Nelsar.Axia.Contracts.Common;

namespace Nelsar.Axia.PluginSdk;

/// <summary>
/// Intercepts user creation and update operations in the host pipeline.
/// Note: passwords are never exposed to plugin hooks.
/// </summary>
public interface IUserMutationHook
{
    Task OnBeforeCreateAsync(UserCreateHookContext context, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    Task OnAfterCreateAsync(UserCreatedHookContext context, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    Task OnBeforeUpdateAsync(UserUpdateHookContext context, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    Task OnAfterUpdateAsync(UserUpdatedHookContext context, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class UserCreateHookContext
{
    public required string Email { get; init; }
    public required string Name { get; init; }
    public IReadOnlyDictionary<string, string?> ExtraAttributes { get; init; } =
        new Dictionary<string, string?>();

    private readonly Dictionary<string, string?> _directoryAttributes = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string?> DirectoryAttributes => _directoryAttributes;

    public void SetDirectoryAttribute(string attributeName, string? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(attributeName);
        _directoryAttributes[attributeName] = value;
    }
}

public sealed class UserCreatedHookContext
{
    public required UserDto User { get; init; }
    public IReadOnlyDictionary<string, string?> ExtraAttributes { get; init; } =
        new Dictionary<string, string?>();
}

public sealed class UserUpdateHookContext
{
    public required Guid UserId { get; init; }
    public required string Name { get; init; }
    public string? Email { get; init; }
    public IReadOnlyDictionary<string, string?> ExtraAttributes { get; init; } =
        new Dictionary<string, string?>();

    private readonly Dictionary<string, string?> _directoryAttributes = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, string?> DirectoryAttributes => _directoryAttributes;

    public void SetDirectoryAttribute(string attributeName, string? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(attributeName);
        _directoryAttributes[attributeName] = value;
    }
}

public sealed class UserUpdatedHookContext
{
    public required UserDto User { get; init; }
    public IReadOnlyDictionary<string, string?> ExtraAttributes { get; init; } =
        new Dictionary<string, string?>();
}
