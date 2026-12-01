using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Services;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;
using EduQuest.Infrastructure.Data;
using EduQuest.Infrastructure.Data.Repositories;
using EduQuest.Infrastructure.Data.Seed;
using EduQuest.Infrastructure.Data.Services;
using EduQuest.Web.Components;
using EduQuest.Web.Endpoints;
using EduQuest.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

// The interface is in English; format dates and numbers accordingly regardless of the server locale.
var appCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = appCulture;
System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = appCulture;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Database connection string not found."
    );

builder.Services.AddDbContext<EduQuestDbContext>(options =>
    options.UseMySql(
        connectionString,
        ServerVersion.AutoDetect(connectionString)
    )
);

// Configuration (centralised, adjustable in appsettings.json)
builder.Services.AddSingleton(builder.Configuration.GetSection(GameSettings.SectionName).Get<GameSettings>() ?? new GameSettings());
builder.Services.AddSingleton(builder.Configuration.GetSection(LearningSettings.SectionName).Get<LearningSettings>() ?? new LearningSettings());
builder.Services.AddSingleton(builder.Configuration.GetSection(ProgressionSettings.SectionName).Get<ProgressionSettings>() ?? new ProgressionSettings());

// Repositories
builder.Services.AddScoped(
    typeof(IGenericRepository<>),
    typeof(GenericRepository<>)
);
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ILevelRepository, LevelRepository>();
builder.Services.AddScoped<ITopicRepository, TopicRepository>();
builder.Services.AddScoped<IQuestionRepository, QuestionRepository>();
builder.Services.AddScoped<IGameRepository, GameRepository>();

// Application services
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<ILevelService, LevelService>();
builder.Services.AddScoped<ITopicService, TopicService>();
builder.Services.AddScoped<IQuestionService, QuestionService>();
builder.Services.AddScoped<IGameService, GameService>();
builder.Services.AddScoped<IRevisionService, RevisionService>();
builder.Services.AddScoped<IAnalyticsService, AnalyticsService>();
builder.Services.AddScoped<IGamificationService, GamificationService>();
builder.Services.AddScoped<IQuestionImportService, QuestionImportService>();
builder.Services.AddScoped<IUserAdminService, UserAdminService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<IProgressionService, ProgressionService>();
builder.Services.AddScoped<ICompanionService, CompanionService>();
builder.Services.AddScoped<IBossService, BossService>();
builder.Services.AddScoped<IAdventureAdminService, AdventureAdminService>();

// Web services
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddSingleton<IAccountEmailSender, LoggingAccountEmailSender>();
builder.Services.AddScoped<RewardNotifications>();

// Identity
builder.Services.AddIdentityCore<ApplicationUser>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddRoles<IdentityRole>()
.AddEntityFrameworkStores<EduQuestDbContext>()
.AddSignInManager()
.AddDefaultTokenProviders();

// Locked accounts and role changes take effect within a minute.
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddCookie(IdentityConstants.ApplicationScheme, options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/auth/logout";
        options.AccessDeniedPath = "/access-denied";
        options.ReturnUrlParameter = "returnUrl";
        options.SlidingExpiration = true;
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.Events.OnValidatePrincipal = SecurityStampValidator.ValidatePrincipalAsync;
    });

builder.Services.AddAuthorization();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<AuthenticationStateProvider, RevalidatingIdentityAuthenticationStateProvider>();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var app = builder.Build();

await InitializeDatabaseAsync(app);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Avoid HTTPS redirects in the http-only launch profile (port 5069).
// Redirecting CSS/JS to a non-listening HTTPS port leaves pages unstyled.
var httpsPort = Environment.GetEnvironmentVariable("ASPNETCORE_HTTPS_PORT");
if (!string.IsNullOrWhiteSpace(httpsPort) ||
    app.Urls.Any(u => u.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) ||
    app.Configuration["ASPNETCORE_URLS"]?.Contains("https://", StringComparison.OrdinalIgnoreCase) == true)
{
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseStatusCodePagesWithReExecute("/not-found");
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

app.MapAccountEndpoints();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

static async Task InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("EduQuest.Startup");
    var dbContext = services.GetRequiredService<EduQuestDbContext>();

    var pending = (await dbContext.Database.GetPendingMigrationsAsync()).ToList();
    if (pending.Count > 0)
    {
        logger.LogError(
            "The database has {Count} pending migration(s): {Migrations}. Run 'dotnet ef database update --project EduQuest.Infrastructure --startup-project EduQuest.Web'. Seeding was skipped.",
            pending.Count, string.Join(", ", pending));
        return;
    }

    await IdentitySeeder.SeedAsync(
        services.GetRequiredService<RoleManager<IdentityRole>>(),
        services.GetRequiredService<UserManager<ApplicationUser>>(),
        app.Configuration,
        logger);

    await EduQuestSeeder.SeedAsync(dbContext, logger);
}

/// <summary>Exposed for integration tests.</summary>
public partial class Program;
