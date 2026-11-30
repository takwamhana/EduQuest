namespace EduQuest.Application.Settings;

/// <summary>Game engine configuration, bound from the "Game" section of appsettings.json.</summary>
public sealed class GameSettings
{
    public const string SectionName = "Game";

    /// <summary>Number of questions drawn for each game session.</summary>
    public int QuestionsPerSession { get; set; } = 10;

    /// <summary>Questions seen in this many recent sessions are avoided when alternatives exist.</summary>
    public int RecentSessionsToAvoid { get; set; } = 5;

    /// <summary>An unfinished session younger than this is resumed instead of starting a new one.</summary>
    public int ResumeWindowHours { get; set; } = 24;
}

/// <summary>
/// Thresholds of the transparent, rule-based adaptive learning system, bound from the
/// "Learning" section of appsettings.json.
/// </summary>
public sealed class LearningSettings
{
    public const string SectionName = "Learning";

    /// <summary>At or above this success rate (%), a harder challenge is recommended.</summary>
    public int HarderChallengeThreshold { get; set; } = 90;

    /// <summary>At or above this success rate (%), the student keeps the current difficulty.</summary>
    public int ContinueThreshold { get; set; } = 70;

    /// <summary>At or above this success rate (%), targeted practice is recommended; below it, review.</summary>
    public int TargetedPracticeThreshold { get; set; } = 50;

    /// <summary>Minimum answers in a topic before it is classified as strong or weak.</summary>
    public int MinimumAnswersForTopicInsight { get; set; } = 4;
}
