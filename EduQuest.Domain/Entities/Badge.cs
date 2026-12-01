
namespace EduQuest.Domain.Entities;

public enum BadgeCriteria
{
    GamesCompleted = 1,
    PerfectGames = 2,
    CategoryGamesCompleted = 3,
    CategoryCorrectAnswers = 4,
    QuestionsMastered = 5,
    RevisionsCompleted = 6,
    StreakDays = 7,
    CorrectAnswers = 8,
    BossesDefeated = 9,
    SkillsMastered = 10,
    ZonesCompleted = 11
}

public class Badge
{
    public int Id { get; set; }

    /// <summary>Stable key used by the seeder (for example FIRST_GAME).</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Icon { get; set; } = "🏆";

    public BadgeCriteria Criteria { get; set; }

    /// <summary>Value the criteria must reach (games, answers, days...).</summary>
    public int Threshold { get; set; }

    /// <summary>Only for category-based criteria.</summary>
    public int? CategoryId { get; set; }

    public int XpReward { get; set; }

    public Category? Category { get; set; }

    public ICollection<UserBadge> UserBadges { get; set; }
        = new List<UserBadge>();
}
