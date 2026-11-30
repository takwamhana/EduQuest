namespace EduQuest.Application.Interfaces.Services;

/// <summary>
/// The authenticated user of the current request or Blazor circuit. Services use it to enforce
/// authorization server-side instead of trusting identifiers or roles supplied by the UI.
/// </summary>
public interface ICurrentUserService
{
    Task<string?> GetUserIdAsync();

    Task<bool> IsInRoleAsync(string role);

    /// <summary>Returns the user id or throws <see cref="UnauthorizedAccessException"/>.</summary>
    Task<string> RequireUserIdAsync();

    /// <summary>Throws <see cref="UnauthorizedAccessException"/> unless the user has the role.</summary>
    Task EnsureInRoleAsync(string role);
}
