using EduQuest.Application.Models;

namespace EduQuest.Application.Interfaces.Services;

/// <summary>Imports questions from the structured JSON format (see Data/Seed/QuestionBank). Admin only.</summary>
public interface IQuestionImportService
{
    Task<ImportReport> ImportAsync(Stream json);
}

/// <summary>User administration. Every method requires the Admin role.</summary>
public interface IUserAdminService
{
    Task<PagedResult<UserListItem>> SearchAsync(string? search, string? role, int page, int pageSize);

    Task SetLockedAsync(string userId, bool locked);

    Task SetAdminAsync(string userId, bool isAdmin);
}

public sealed record ProfileView(string UserName, string DisplayName, string Email, DateTime CreatedAt, IReadOnlyList<string> Roles);

/// <summary>The signed-in user's own profile.</summary>
public interface IProfileService
{
    Task<ProfileView?> GetProfileAsync();

    Task UpdateDisplayNameAsync(string displayName);
}
