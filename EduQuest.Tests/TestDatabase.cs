using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Services;
using EduQuest.Application.Settings;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;
using EduQuest.Infrastructure.Data;
using EduQuest.Infrastructure.Data.Repositories;
using EduQuest.Infrastructure.Data.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Tests;

/// <summary>A real relational database (SQLite in memory) wired with the production repositories and services.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        Context = CreateContext();
        Context.Database.EnsureCreated();
    }

    public EduQuestDbContext Context { get; }

    public FakeCurrentUser CurrentUser { get; } = new();

    public GameSettings GameSettings { get; } = new() { QuestionsPerSession = 10, RecentSessionsToAvoid = 5, ResumeWindowHours = 24 };

    public EduQuestDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<EduQuestDbContext>().UseSqlite(_connection).Options);

    public ProgressionSettings ProgressionSettings { get; } = new();

    public ProgressionService Progression() => new(Context, ProgressionSettings, new LearningSettings());

    public GamificationService Gamification() => new(Context, Progression());

    public RevisionService Revision() => new(Context, Gamification());

    public CompanionService Companion() => new(Context, Progression(), Gamification(), ProgressionSettings);

    public BossService Bosses(int seed = 7) => new(
        Context,
        new GameRepository(Context),
        new QuestionRepository(Context),
        Revision(),
        Gamification(),
        Progression(),
        GameSettings)
    { Random = new Random(seed) };

    public AdventureAdminService AdventureAdmin() => new(Context, CurrentUser);

    public GameService Game(int seed = 42) => new(
        new GameRepository(Context),
        new QuestionRepository(Context),
        new CategoryRepository(Context),
        new LevelRepository(Context),
        new TopicRepository(Context),
        Revision(),
        Gamification(),
        Progression(),
        GameSettings,
        new LearningSettings())
    { Random = new Random(seed) };

    public QuestionService Questions() => new(
        new QuestionRepository(Context), new CategoryRepository(Context), new LevelRepository(Context), new TopicRepository(Context), CurrentUser);

    public CategoryService Categories() => new(new CategoryRepository(Context), CurrentUser);

    /// <summary>Creates a category with one topic, three levels and <paramref name="questionsPerLevel"/> questions per level.</summary>
    public SeededContent Seed(int questionsPerLevel)
    {
        var levels = new[]
        {
            new Level { Name = "Easy", LevelNumber = 1 },
            new Level { Name = "Medium", LevelNumber = 2, RequiredScore = 100 },
            new Level { Name = "Hard", LevelNumber = 3, RequiredScore = 200 }
        };
        Context.Levels.AddRange(levels);

        var category = new Category { Name = "Math", Icon = "🔢", Description = "Numbers" };
        var topic = new Topic { Name = "Addition", Category = category };
        Context.Categories.Add(category);
        Context.Topics.Add(topic);

        foreach (var level in levels)
        {
            for (var i = 1; i <= questionsPerLevel; i++)
            {
                Context.Questions.Add(new Question
                {
                    Text = $"{level.Name} question {i}: what is {i} + {i}?",
                    Explanation = $"{i} + {i} = {2 * i}.",
                    Points = 10 * level.LevelNumber,
                    Category = category,
                    Topic = topic,
                    Level = level,
                    Options =
                    {
                        new AnswerOption { Text = (2 * i).ToString(), IsCorrect = true },
                        new AnswerOption { Text = (2 * i + 1).ToString() },
                        new AnswerOption { Text = (2 * i - 1).ToString() },
                        new AnswerOption { Text = (2 * i + 2).ToString() }
                    }
                });
            }
        }

        Context.Badges.Add(new Badge { Code = "FIRST_GAME", Name = "First Game", Criteria = BadgeCriteria.GamesCompleted, Threshold = 1, XpReward = 10 });
        Context.SaveChanges();
        return new SeededContent(category, topic, levels);
    }

    public int CorrectOptionId(int questionId) =>
        Context.AnswerOptions.AsNoTracking().Single(option => option.QuestionId == questionId && option.IsCorrect).Id;

    public int WrongOptionId(int questionId) =>
        Context.AnswerOptions.AsNoTracking().First(option => option.QuestionId == questionId && !option.IsCorrect).Id;

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}

public sealed record SeededContent(Category Category, Topic Topic, Level[] Levels);

public sealed class FakeCurrentUser : ICurrentUserService
{
    public string? UserId { get; set; }
    public HashSet<string> Roles { get; } = new();

    public void SignInAs(string userId, params string[] roles)
    {
        UserId = userId;
        Roles.Clear();
        foreach (var role in roles) Roles.Add(role);
    }

    public Task<string?> GetUserIdAsync() => Task.FromResult(UserId);
    public Task<bool> IsInRoleAsync(string role) => Task.FromResult(UserId is not null && Roles.Contains(role));
    public Task<string> RequireUserIdAsync() => UserId is null ? throw new UnauthorizedAccessException() : Task.FromResult(UserId);
    public async Task EnsureInRoleAsync(string role)
    {
        if (!await IsInRoleAsync(role)) throw new UnauthorizedAccessException();
    }

    public static string AdminRole => Domain.Constants.Roles.Admin;
}
