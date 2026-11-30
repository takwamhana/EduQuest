namespace EduQuest.Application.Models;

public sealed record BadgeView(
    string Code,
    string Name,
    string Description,
    string Icon,
    int XpReward,
    bool Earned,
    DateTime? EarnedAt,
    int Progress,
    int Threshold);

public sealed record DailyQuestView(
    string Code,
    string Title,
    string Icon,
    int Progress,
    int Target,
    int XpReward,
    bool Completed);

public sealed class RewardSummary
{
    public int XpGained { get; set; }
    public int LevelBefore { get; set; }
    public int LevelAfter { get; set; }
    public List<string> Reasons { get; } = new();
    public List<BadgeView> NewBadges { get; } = new();
    public List<DailyQuestView> CompletedQuests { get; } = new();
    public bool LeveledUp => LevelAfter > LevelBefore;
}

public sealed class PlayerProgressView
{
    public int XpPoints { get; init; }
    public int Level { get; init; } = 1;
    public string LevelTitle { get; init; } = string.Empty;
    public int XpIntoLevel { get; init; }
    public int XpForNextLevel { get; init; }
    public int CurrentStreak { get; init; }
    public int LongestStreak { get; init; }
    public IReadOnlyList<XpEntryView> RecentXp { get; init; } = Array.Empty<XpEntryView>();
}

public sealed record XpEntryView(DateTime When, int Amount, string Reason);
