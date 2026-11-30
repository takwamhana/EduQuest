using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.RegularExpressions;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;
using EduQuest.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace EduQuest.Web.Endpoints;

/// <summary>
/// Cookie-based account endpoints. Blazor Server cannot write authentication cookies from a
/// circuit, so the auth pages post regular HTML forms here.
///
/// Every endpoint requires a valid antiforgery token (CSRF protection). The check is done by
/// <see cref="ValidateAntiforgeryAsync"/> instead of the default middleware so that a stale token
/// (for example a tab rendered before signing in or out elsewhere) sends the user back to a
/// fresh form with a clear message instead of a server error.
/// </summary>
public static partial class AccountEndpoints
{
    public static void MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth")
            .DisableAntiforgery()
            .AddEndpointFilter(ValidateAntiforgeryAsync);

        group.MapPost("/login", LoginAsync);
        group.MapPost("/register", RegisterAsync);
        group.MapPost("/logout", async (SignInManager<ApplicationUser> signInManager) =>
        {
            await signInManager.SignOutAsync();
            return Results.LocalRedirect("/");
        });
        group.MapPost("/forgot-password", ForgotPasswordAsync);
        group.MapPost("/reset-password", ResetPasswordAsync);
        group.MapPost("/change-password", ChangePasswordAsync).RequireAuthorization();
    }

    private static async Task<IResult> LoginAsync(
        HttpContext http,
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IFormCollection form)
    {
        var login = form["userName"].ToString().Trim();
        var password = form["password"].ToString();
        var returnUrl = SafeLocalUrl(form["returnUrl"].ToString());
        var remember = form["rememberMe"].ToString() is "true" or "on";

        string Fail(string code) =>
            $"/login?error={code}" + (returnUrl is null ? "" : "&returnUrl=" + Uri.EscapeDataString(returnUrl));

        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrEmpty(password))
        {
            return Results.LocalRedirect(Fail("missing"));
        }

        var user = login.Contains('@')
            ? await userManager.FindByEmailAsync(login) ?? await userManager.FindByNameAsync(login)
            : await userManager.FindByNameAsync(login);

        if (user is null)
        {
            return Results.LocalRedirect(Fail("invalid"));
        }

        var result = await signInManager.PasswordSignInAsync(user, password, remember, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            return Results.LocalRedirect(Fail("locked"));
        }

        if (!result.Succeeded)
        {
            return Results.LocalRedirect(Fail("invalid"));
        }

        var isAdmin = await userManager.IsInRoleAsync(user, Roles.Admin);
        var home = isAdmin ? "/admin/dashboard" : "/student/dashboard";

        // Never send someone to a page their role cannot open.
        if (returnUrl is not null && (isAdmin || !returnUrl.StartsWith("/admin", StringComparison.OrdinalIgnoreCase)))
        {
            return Results.LocalRedirect(returnUrl);
        }

        return Results.LocalRedirect(home);
    }

    private static async Task<IResult> RegisterAsync(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        IFormCollection form)
    {
        var fullName = form["fullName"].ToString().Trim();
        var userName = form["username"].ToString().Trim();
        var email = form["email"].ToString().Trim();
        var password = form["password"].ToString();
        var confirmPassword = form["confirmPassword"].ToString();

        string Fail(string code) =>
            $"/register?error={code}&username={Uri.EscapeDataString(userName)}&fullName={Uri.EscapeDataString(fullName)}";

        if (fullName.Length is < 2 or > 100) return Results.LocalRedirect(Fail("fullname"));
        if (!UserNamePattern().IsMatch(userName)) return Results.LocalRedirect(Fail("username"));
        if (email.Length > 256 || !new EmailAddressAttribute().IsValid(email)) return Results.LocalRedirect(Fail("email"));
        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal)) return Results.LocalRedirect(Fail("mismatch"));

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            DisplayName = fullName,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            var code = result.Errors.Select(error => error.Code).FirstOrDefault() switch
            {
                "DuplicateUserName" => "taken-username",
                "DuplicateEmail" => "taken-email",
                "InvalidUserName" => "username",
                "InvalidEmail" => "email",
                { } c when c.StartsWith("Password", StringComparison.Ordinal) => "weak-password",
                _ => "failed"
            };
            return Results.LocalRedirect(Fail(code));
        }

        // Public registration always creates a Student. The role never comes from the form.
        await userManager.AddToRoleAsync(user, Roles.Student);
        await signInManager.SignInAsync(user, isPersistent: false);
        return Results.LocalRedirect("/student/dashboard");
    }

    private static async Task<IResult> ForgotPasswordAsync(
        HttpContext http,
        UserManager<ApplicationUser> userManager,
        IAccountEmailSender emailSender,
        IFormCollection form)
    {
        var email = form["email"].ToString().Trim();
        var user = string.IsNullOrWhiteSpace(email) ? null : await userManager.FindByEmailAsync(email);

        if (user is not null)
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var encoded = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var link = $"{http.Request.Scheme}://{http.Request.Host}/reset-password?email={Uri.EscapeDataString(email)}&token={encoded}";
            await emailSender.SendPasswordResetLinkAsync(email, link);
        }

        // Same response whether or not the account exists, so emails cannot be enumerated.
        return Results.LocalRedirect("/forgot-password?sent=1");
    }

    private static async Task<IResult> ResetPasswordAsync(UserManager<ApplicationUser> userManager, IFormCollection form)
    {
        var email = form["email"].ToString().Trim();
        var token = form["token"].ToString();
        var password = form["password"].ToString();
        var confirmPassword = form["confirmPassword"].ToString();

        string Fail(string code) =>
            $"/reset-password?error={code}&email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";

        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            return Results.LocalRedirect(Fail("mismatch"));
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return Results.LocalRedirect(Fail("invalid"));
        }

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(token));
        }
        catch (FormatException)
        {
            return Results.LocalRedirect(Fail("invalid"));
        }

        var result = await userManager.ResetPasswordAsync(user, decoded, password);
        if (!result.Succeeded)
        {
            var weak = result.Errors.Any(error => error.Code.StartsWith("Password", StringComparison.Ordinal));
            return Results.LocalRedirect(Fail(weak ? "weak-password" : "invalid"));
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return Results.LocalRedirect("/login?reset=1");
    }

    private static async Task<IResult> ChangePasswordAsync(
        HttpContext http,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IFormCollection form)
    {
        var user = await userManager.GetUserAsync(http.User);
        if (user is null)
        {
            return Results.LocalRedirect("/login");
        }

        var current = form["currentPassword"].ToString();
        var next = form["newPassword"].ToString();
        if (!string.Equals(next, form["confirmPassword"].ToString(), StringComparison.Ordinal))
        {
            return Results.LocalRedirect("/profile?password=mismatch");
        }

        var result = await userManager.ChangePasswordAsync(user, current, next);
        if (!result.Succeeded)
        {
            var code = result.Errors.Any(error => error.Code == "PasswordMismatch") ? "wrong" : "weak";
            return Results.LocalRedirect($"/profile?password={code}");
        }

        await signInManager.RefreshSignInAsync(user);
        return Results.LocalRedirect("/profile?password=changed");
    }

    private static async ValueTask<object?> ValidateAntiforgeryAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var antiforgery = http.RequestServices.GetRequiredService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>();
        if (await antiforgery.IsRequestValidAsync(http))
        {
            return await next(context);
        }

        // Stale or missing token: never perform the action, send the user to a freshly rendered form.
        return Results.LocalRedirect(http.Request.Path.Value?.ToLowerInvariant() switch
        {
            "/auth/logout" => "/logout",
            "/auth/register" => "/register?error=expired",
            "/auth/change-password" => "/profile?password=expired",
            "/auth/forgot-password" or "/auth/reset-password" => "/forgot-password?error=expired",
            _ => "/login?error=expired"
        });
    }

    /// <summary>Accepts only site-relative URLs ("/x"), rejecting "//host" and "/\host" open redirects.</summary>
    public static string? SafeLocalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || url[0] != '/' || url == "/")
        {
            return null;
        }

        if (url.Length > 1 && (url[1] == '/' || url[1] == '\\'))
        {
            return null;
        }

        var path = url.Split('?')[0].ToLowerInvariant();
        return path is "/login" or "/register" or "/forgot-password" or "/reset-password" or "/access-denied"
            ? null
            : url;
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{3,50}$")]
    private static partial Regex UserNamePattern();
}
