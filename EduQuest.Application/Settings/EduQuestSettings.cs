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

    /// <summary>Fox hints (one wrong option removed) available per mission, after a first mistake.</summary>
    public int HintsPerMission { get; set; } = 2;
}

/// <summary>
/// Skill mastery, adventure rewards and fox evolution, bound from the "Progression" section of
/// appsettings.json. Every threshold of the progression system lives here.
/// </summary>
public sealed class ProgressionSettings
{
    public const string SectionName = "Progression";

    /// <summary>Only the most recent attempts of a skill count towards its mastery.</summary>
    public int MasteryWindow { get; set; } = 20;

    /// <summary>Weight of each older attempt relative to the next newer one (1 = all attempts weigh the same).</summary>
    public double MasteryRecencyDecay { get; set; } = 0.9;

    /// <summary>Different questions a student must have answered before a skill can be fully mastered.</summary>
    public int MasteryMinimumQuestions { get; set; } = 8;

    /// <summary>Mastery (%) from which a skill is "Practicing" rather than "Learning".</summary>
    public int PracticingPercent { get; set; } = 50;

    public int SkillMasteredXp { get; set; } = 30;

    public int ZoneCompletedXp { get; set; } = 25;

    public int ZoneMasteredXp { get; set; } = 50;

    public StageRequirement BraveAdventurer { get; set; } = new() { MinXp = 250, MinMissions = 5, MinSkillsMastered = 2, MinBossesDefeated = 0 };

    public StageRequirement LegendaryGuardian { get; set; } = new() { MinXp = 1200, MinMissions = 20, MinSkillsMastered = 8, MinBossesDefeated = 2 };
}

/// <summary>Every value must be reached for the fox to evolve to the stage.</summary>
public sealed class StageRequirement
{
    public int MinXp { get; set; }

    public int MinMissions { get; set; }

    public int MinSkillsMastered { get; set; }

    public int MinBossesDefeated { get; set; }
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
