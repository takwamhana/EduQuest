using System.Text.Json;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;
using EduQuest.Infrastructure.Data.Seed;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

public class QuestionImportService : IQuestionImportService
{
    private readonly EduQuestDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public QuestionImportService(EduQuestDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async Task<ImportReport> ImportAsync(Stream json)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        QuestionBankFile file;
        try
        {
            file = await QuestionBankImporter.ParseAsync(json);
        }
        catch (JsonException exception)
        {
            return new ImportReport(0, 0, 0, 0, new[] { "The file is not valid question bank JSON: " + exception.Message });
        }

        return await QuestionBankImporter.ImportAsync(_context, file);
    }
}

public class UserAdminService : IUserAdminService
{
    private readonly EduQuestDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public UserAdminService(EduQuestDbContext context, UserManager<ApplicationUser> userManager, ICurrentUserService currentUser)
    {
        _context = context;
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<UserListItem>> SearchAsync(string? search, string? role, int page, int pageSize)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 100);

        var query = _context.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(user => user.UserName!.Contains(term) || user.Email!.Contains(term) || user.DisplayName.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            var roleId = await _context.Roles.Where(item => item.Name == role).Select(item => item.Id).FirstOrDefaultAsync();
            query = query.Where(user => _context.UserRoles.Any(link => link.UserId == user.Id && link.RoleId == roleId));
        }

        var total = await query.CountAsync();
        var users = await query
            .OrderByDescending(user => user.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(user => new { user.Id, user.UserName, user.DisplayName, user.Email, user.CreatedAt, user.LockoutEnd })
            .ToListAsync();

        var ids = users.Select(user => user.Id).ToList();
        var roles = (await _context.UserRoles.AsNoTracking()
                .Where(link => ids.Contains(link.UserId))
                .Join(_context.Roles, link => link.RoleId, item => item.Id, (link, item) => new { link.UserId, item.Name })
                .ToListAsync())
            .GroupBy(row => row.UserId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<string>)group.Select(row => row.Name ?? "").OrderBy(name => name).ToList());
        var games = await _context.GameSessions.AsNoTracking()
            .Where(session => ids.Contains(session.PlayerId) && session.CompletedAt != null)
            .GroupBy(session => session.PlayerId)
            .Select(group => new { PlayerId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.PlayerId, row => row.Count);
        var xp = await _context.PlayerProgresses.AsNoTracking()
            .Where(progress => ids.Contains(progress.PlayerId))
            .ToDictionaryAsync(progress => progress.PlayerId, progress => progress.XpPoints);

        var now = DateTimeOffset.UtcNow;
        var items = users.Select(user => new UserListItem(
            user.Id,
            user.UserName ?? string.Empty,
            user.DisplayName,
            user.Email ?? string.Empty,
            roles.TryGetValue(user.Id, out var userRoles) ? userRoles : Array.Empty<string>(),
            user.CreatedAt,
            user.LockoutEnd.HasValue && user.LockoutEnd.Value > now,
            games.TryGetValue(user.Id, out var count) ? count : 0,
            xp.TryGetValue(user.Id, out var points) ? points : 0)).ToList();

        return new PagedResult<UserListItem>(items, page, pageSize, total);
    }

    public async Task SetLockedAsync(string userId, bool locked)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        if (userId == await _currentUser.GetUserIdAsync())
        {
            throw new InvalidOperationException("You cannot lock your own account.");
        }

        var user = await _userManager.FindByIdAsync(userId) ?? throw new KeyNotFoundException("User not found.");
        if (locked)
        {
            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            await _userManager.UpdateSecurityStampAsync(user); // Signs the user out at the next validation.
        }
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
        }
    }

    public async Task SetAdminAsync(string userId, bool isAdmin)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        if (!isAdmin && userId == await _currentUser.GetUserIdAsync())
        {
            throw new InvalidOperationException("You cannot remove your own administrator role.");
        }

        var user = await _userManager.FindByIdAsync(userId) ?? throw new KeyNotFoundException("User not found.");
        var alreadyAdmin = await _userManager.IsInRoleAsync(user, Roles.Admin);

        if (isAdmin && !alreadyAdmin)
        {
            EnsureSucceeded(await _userManager.AddToRoleAsync(user, Roles.Admin));
        }
        else if (!isAdmin && alreadyAdmin)
        {
            if ((await _userManager.GetUsersInRoleAsync(Roles.Admin)).Count <= 1)
            {
                throw new InvalidOperationException("At least one administrator must remain.");
            }

            EnsureSucceeded(await _userManager.RemoveFromRoleAsync(user, Roles.Admin));
            if (!await _userManager.IsInRoleAsync(user, Roles.Student))
            {
                EnsureSucceeded(await _userManager.AddToRoleAsync(user, Roles.Student));
            }
        }

        await _userManager.UpdateSecurityStampAsync(user); // Refreshes role claims at the next validation.
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
        }
    }
}

public class ProfileService : IProfileService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ICurrentUserService _currentUser;

    public ProfileService(UserManager<ApplicationUser> userManager, ICurrentUserService currentUser)
    {
        _userManager = userManager;
        _currentUser = currentUser;
    }

    public async Task<ProfileView?> GetProfileAsync()
    {
        var user = await _userManager.FindByIdAsync(await _currentUser.RequireUserIdAsync());
        if (user is null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        return new ProfileView(user.UserName ?? string.Empty, user.DisplayName, user.Email ?? string.Empty, user.CreatedAt, roles.ToList());
    }

    public async Task UpdateDisplayNameAsync(string displayName)
    {
        var name = displayName?.Trim() ?? string.Empty;
        if (name.Length is < 2 or > 100)
        {
            throw new ArgumentException("Your full name must be between 2 and 100 characters.");
        }

        var user = await _userManager.FindByIdAsync(await _currentUser.RequireUserIdAsync())
                   ?? throw new KeyNotFoundException("User not found.");
        user.DisplayName = name;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(error => error.Description)));
        }
    }
}
