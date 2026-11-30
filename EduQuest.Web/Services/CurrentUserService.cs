using System.Security.Claims;
using EduQuest.Application.Interfaces.Services;
using Microsoft.AspNetCore.Components.Authorization;

namespace EduQuest.Web.Services;

/// <summary>
/// Resolves the signed-in user from the Blazor authentication state (circuit) or, outside a
/// circuit, from the HTTP request. Identity always comes from the authentication cookie.
/// </summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(AuthenticationStateProvider authenticationStateProvider, IHttpContextAccessor httpContextAccessor)
    {
        _authenticationStateProvider = authenticationStateProvider;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<string?> GetUserIdAsync()
    {
        var user = await GetPrincipalAsync();
        return user.Identity?.IsAuthenticated == true ? user.FindFirstValue(ClaimTypes.NameIdentifier) : null;
    }

    public async Task<bool> IsInRoleAsync(string role)
    {
        var user = await GetPrincipalAsync();
        return user.Identity?.IsAuthenticated == true && user.IsInRole(role);
    }

    public async Task<string> RequireUserIdAsync()
    {
        return await GetUserIdAsync() ?? throw new UnauthorizedAccessException("You must be signed in.");
    }

    public async Task EnsureInRoleAsync(string role)
    {
        if (!await IsInRoleAsync(role))
        {
            throw new UnauthorizedAccessException($"This action requires the {role} role.");
        }
    }

    private async Task<ClaimsPrincipal> GetPrincipalAsync()
    {
        try
        {
            return (await _authenticationStateProvider.GetAuthenticationStateAsync()).User;
        }
        catch (InvalidOperationException)
        {
            // Not inside a Blazor render (for example a minimal API endpoint).
            return _httpContextAccessor.HttpContext?.User ?? new ClaimsPrincipal(new ClaimsIdentity());
        }
    }
}
