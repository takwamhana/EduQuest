namespace EduQuest.Domain.Entities;

public class PlayerProgress
{
    public int Id { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public int XpPoints { get; set; }
    public int CurrentLevel { get; set; } = 1;
    public int DailyStreak { get; set; }
    public int LongestStreak { get; set; }

    /// <summary>UTC date of the last learning activity, used for streaks.</summary>
    public DateTime? LastActivityDate { get; set; }
}
