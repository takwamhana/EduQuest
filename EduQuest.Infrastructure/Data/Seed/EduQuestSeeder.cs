using System.Reflection;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduQuest.Infrastructure.Data.Seed;

/// <summary>
/// Idempotent content seeding. Reference data (levels, base categories, badges) is ensured on every
/// start; one-time operations (question bank import, legacy cleanup) are recorded in SeedHistory so
/// they never run twice and never undo an administrator's changes.
/// </summary>
public static class EduQuestSeeder
{
    public const string QuestionBankSeedKey = "question-bank-v1";
    public const string LegacyCleanupSeedKey = "legacy-untopiced-questions-deactivated";

    private static readonly Dictionary<string, (string Icon, string Description)> BaseCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Math"] = ("🔢", "Build number sense and problem-solving skills, from first sums to fractions and geometry."),
        ["Memory"] = ("🧠", "Sharpen attention, pattern recognition and logical thinking."),
        ["Vocabulary"] = ("📚", "Discover new words, master spelling and understand how words relate."),
        ["Science"] = ("🔬", "Explore the human body, living things, forces and the world around us.")
    };

    // Descriptions written by earlier versions of the seeder, replaced by the English ones above.
    private static readonly HashSet<string> LegacyDescriptions = new(StringComparer.Ordinal)
    {
        "Improve your mathematical skills",
        "Train your memory and concentration",
        "Discover and learn new words",
        "Explore les sciences et découvre le monde"
    };

    public static async Task SeedAsync(EduQuestDbContext context, ILogger? logger = null)
    {
        await EnsureLevelsAsync(context);
        await EnsureBaseCategoriesAsync(context);
        await DeactivateLegacyQuestionsAsync(context, logger);
        await ImportQuestionBankAsync(context, logger);
        await EnsureBadgesAsync(context);
        await AdventureSeeder.SeedAsync(context, logger);
    }

    private static async Task EnsureLevelsAsync(EduQuestDbContext context)
    {
        if (await context.Levels.AnyAsync())
        {
            return;
        }

        context.Levels.AddRange(
            new Level { Name = "Easy", LevelNumber = 1, RequiredScore = 0 },
            new Level { Name = "Medium", LevelNumber = 2, RequiredScore = 100 },
            new Level { Name = "Hard", LevelNumber = 3, RequiredScore = 200 });
        await context.SaveChangesAsync();
    }

    private static async Task EnsureBaseCategoriesAsync(EduQuestDbContext context)
    {
        var categories = await context.Categories.ToListAsync();

        foreach (var (name, (icon, description)) in BaseCategories)
        {
            var category = categories.FirstOrDefault(item => string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
            if (category is null)
            {
                context.Categories.Add(new Category { Name = name, Icon = icon, Description = description, IsActive = true });
                continue;
            }

            if (string.IsNullOrWhiteSpace(category.Icon))
            {
                category.Icon = icon;
            }

            if (string.IsNullOrWhiteSpace(category.Description) || LegacyDescriptions.Contains(category.Description))
            {
                category.Description = description;
            }
        }

        foreach (var category in categories.Where(item => string.IsNullOrWhiteSpace(item.Icon)))
        {
            category.Icon = "🎮";
        }

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// The first versions of EduQuest seeded one French placeholder question per category and level,
    /// without topics. They are deactivated once (not deleted, because game history references them).
    /// </summary>
    private static async Task DeactivateLegacyQuestionsAsync(EduQuestDbContext context, ILogger? logger)
    {
        if (await context.SeedHistory.AnyAsync(item => item.Key == LegacyCleanupSeedKey))
        {
            return;
        }

        var legacy = await context.Questions.Where(question => question.TopicId == null && question.IsActive).ToListAsync();
        foreach (var question in legacy)
        {
            question.IsActive = false;
        }

        context.SeedHistory.Add(new SeedHistory { Key = LegacyCleanupSeedKey, AppliedAt = DateTime.UtcNow });
        await context.SaveChangesAsync();

        if (legacy.Count > 0)
        {
            logger?.LogInformation("Deactivated {Count} legacy placeholder questions without a topic.", legacy.Count);
        }
    }

    private static async Task ImportQuestionBankAsync(EduQuestDbContext context, ILogger? logger)
    {
        if (await context.SeedHistory.AnyAsync(item => item.Key == QuestionBankSeedKey))
        {
            return;
        }

        var assembly = typeof(EduQuestSeeder).Assembly;
        var resources = assembly.GetManifestResourceNames()
            .Where(name => name.Contains(".QuestionBank.", StringComparison.Ordinal) && name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name)
            .ToList();

        int imported = 0, skipped = 0;
        foreach (var resource in resources)
        {
            await using var stream = assembly.GetManifestResourceStream(resource)
                ?? throw new InvalidOperationException($"Seed resource {resource} could not be opened.");
            var file = await QuestionBankImporter.ParseAsync(stream);
            var report = await QuestionBankImporter.ImportAsync(context, file);
            imported += report.QuestionsImported;
            skipped += report.QuestionsSkipped;

            foreach (var error in report.Errors)
            {
                logger?.LogWarning("Question bank seed ({Resource}): {Error}", resource, error);
            }
        }

        context.SeedHistory.Add(new SeedHistory { Key = QuestionBankSeedKey, AppliedAt = DateTime.UtcNow });
        await context.SaveChangesAsync();
        logger?.LogInformation("Question bank seeded from {Files} files: {Imported} imported, {Skipped} skipped.", resources.Count, imported, skipped);
    }

    private static async Task EnsureBadgesAsync(EduQuestDbContext context)
    {
        var categoryIds = await context.Categories.ToDictionaryAsync(category => category.Name, category => category.Id, StringComparer.OrdinalIgnoreCase);
        var existing = (await context.Badges.Select(badge => new { badge.Code, badge.Name }).ToListAsync());
        var existingCodes = existing.Select(badge => badge.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingNames = existing.Select(badge => badge.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        int? Category(string name) => categoryIds.TryGetValue(name, out var id) ? id : null;

        var definitions = new[]
        {
            new Badge { Code = "FIRST_GAME", Name = "First Game", Icon = "🎮", Description = "Complete your first game.", Criteria = BadgeCriteria.GamesCompleted, Threshold = 1, XpReward = 10 },
            new Badge { Code = "PERFECT_SCORE", Name = "Perfect Score", Icon = "💯", Description = "Answer every question of a game correctly.", Criteria = BadgeCriteria.PerfectGames, Threshold = 1, XpReward = 20 },
            new Badge { Code = "MATH_EXPLORER", Name = "Math Explorer", Icon = "🔢", Description = "Complete 5 Math games.", Criteria = BadgeCriteria.CategoryGamesCompleted, Threshold = 5, CategoryId = Category("Math"), XpReward = 25 },
            new Badge { Code = "SCIENCE_MASTER", Name = "Science Master", Icon = "🔬", Description = "Answer 50 Science questions correctly.", Criteria = BadgeCriteria.CategoryCorrectAnswers, Threshold = 50, CategoryId = Category("Science"), XpReward = 40 },
            new Badge { Code = "WORD_WIZARD", Name = "Word Wizard", Icon = "📚", Description = "Answer 50 Vocabulary questions correctly.", Criteria = BadgeCriteria.CategoryCorrectAnswers, Threshold = 50, CategoryId = Category("Vocabulary"), XpReward = 40 },
            new Badge { Code = "MEMORY_CHAMPION", Name = "Memory Champion", Icon = "🧠", Description = "Answer 50 Memory questions correctly.", Criteria = BadgeCriteria.CategoryCorrectAnswers, Threshold = 50, CategoryId = Category("Memory"), XpReward = 40 },
            new Badge { Code = "REVISION_CHAMPION", Name = "Revision Champion", Icon = "🔁", Description = "Master 10 questions in the Revision Room.", Criteria = BadgeCriteria.QuestionsMastered, Threshold = 10, XpReward = 40 },
            new Badge { Code = "STREAK_7", Name = "Seven-Day Streak", Icon = "🔥", Description = "Learn on 7 days in a row.", Criteria = BadgeCriteria.StreakDays, Threshold = 7, XpReward = 50 },
            new Badge { Code = "CENTURY", Name = "Century", Icon = "🎯", Description = "Answer 100 questions correctly.", Criteria = BadgeCriteria.CorrectAnswers, Threshold = 100, XpReward = 30 },
            new Badge { Code = "BOSS_SLAYER", Name = "Boss Slayer", Icon = "⚔️", Description = "Defeat your first boss.", Criteria = BadgeCriteria.BossesDefeated, Threshold = 1, XpReward = 30 },
            new Badge { Code = "REALM_HERO", Name = "Hero of the Realm", Icon = "👑", Description = "Defeat 5 different bosses.", Criteria = BadgeCriteria.BossesDefeated, Threshold = 5, XpReward = 100 },
            new Badge { Code = "SKILL_SPROUT", Name = "Skill Sprout", Icon = "🌱", Description = "Master your first skill.", Criteria = BadgeCriteria.SkillsMastered, Threshold = 1, XpReward = 15 },
            new Badge { Code = "SKILL_TREE", Name = "Mighty Oak", Icon = "🌳", Description = "Master 10 skills.", Criteria = BadgeCriteria.SkillsMastered, Threshold = 10, XpReward = 60 },
            new Badge { Code = "ZONE_EXPLORER", Name = "Zone Explorer", Icon = "🗺️", Description = "Complete every skill of a zone.", Criteria = BadgeCriteria.ZonesCompleted, Threshold = 1, XpReward = 25 }
        };

        var missing = definitions
            .Where(badge => !existingCodes.Contains(badge.Code) && !existingNames.Contains(badge.Name))
            .Where(badge => badge.Criteria is not (BadgeCriteria.CategoryGamesCompleted or BadgeCriteria.CategoryCorrectAnswers) || badge.CategoryId.HasValue)
            .ToList();

        if (missing.Count > 0)
        {
            context.Badges.AddRange(missing);
            await context.SaveChangesAsync();
        }
    }
}
