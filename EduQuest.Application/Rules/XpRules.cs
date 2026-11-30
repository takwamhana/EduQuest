namespace EduQuest.Application.Rules;

/// <summary>XP amounts and the student level curve. Every reward is computed server-side.</summary>
public static class XpRules
{
    /// <summary>Completing a game where every question was answered.</summary>
    public const int GameCompleted = 10;

    /// <summary>Per correct answer, multiplied by the difficulty level number (Easy 1, Medium 2, Hard 3).</summary>
    public const int CorrectAnswerPerLevel = 2;

    public const int PerfectScoreBonus = 15;

    /// <summary>Beating your previous best success rate for the same category and level.</summary>
    public const int ImprovementBonus = 10;

    /// <summary>Correctly answering a question that was due for revision.</summary>
    public const int RevisionCorrect = 5;

    /// <summary>
    /// Completion XP is only granted for this many games per day; correct answers still earn XP.
    /// This stops "farming" XP by replaying very short games.
    /// </summary>
    public const int DailyCompletionBonusLimit = 10;

    /// <summary>A correct answer earns no XP if the same question was already answered correctly in this window.</summary>
    public static readonly TimeSpan RepeatCorrectAnswerWindow = TimeSpan.FromHours(24);

    /// <summary>Total XP needed to reach a level: 0, 100, 300, 600, 1000... (each level needs 100 more than the last).</summary>
    public static int XpRequiredForLevel(int level) => level <= 1 ? 0 : 50 * level * (level - 1);

    public static int LevelForXp(int xp)
    {
        var level = 1;
        while (XpRequiredForLevel(level + 1) <= xp)
        {
            level++;
        }
        return level;
    }

    public static string LevelTitle(int level) => level switch
    {
        <= 2 => "Explorer",
        <= 4 => "Adventurer",
        <= 7 => "Pathfinder",
        <= 10 => "Scholar",
        _ => "Legend"
    };
}

public static class StreakRules
{
    /// <summary>Returns the new streak for an activity on <paramref name="todayUtc"/>.</summary>
    public static int Next(int currentStreak, DateTime? lastActivityDateUtc, DateTime todayUtc)
    {
        var today = todayUtc.Date;
        if (lastActivityDateUtc is null)
        {
            return 1;
        }

        var last = lastActivityDateUtc.Value.Date;
        if (last == today)
        {
            return Math.Max(1, currentStreak);
        }

        return last == today.AddDays(-1) ? currentStreak + 1 : 1;
    }

    /// <summary>The streak shown to the student: it is broken if no activity happened today or yesterday.</summary>
    public static int Current(int storedStreak, DateTime? lastActivityDateUtc, DateTime todayUtc) =>
        lastActivityDateUtc is { } last && last.Date >= todayUtc.Date.AddDays(-1) ? storedStreak : 0;
}
