namespace EduQuest.Domain.Entities;

public enum GameMode
{
    /// <summary>A regular game (a mission when it targets a topic).</summary>
    Mission = 0,
    /// <summary>The question sequence of a boss battle (see <see cref="BossBattle"/>).</summary>
    Boss = 1
}

public class GameSession
{
    public int Id { get; set; }

    public GameMode Mode { get; set; } = GameMode.Mission;

    // ASP.NET Core Identity user identifier
    public string PlayerId { get; set; } = string.Empty;

    public int LevelId { get; set; }

    public int CategoryId { get; set; }

    /// <summary>Optional topic focus. Null means the session draws from every topic of the category.</summary>
    public int? TopicId { get; set; }

    public int Score { get; set; }

    public int CorrectAnswers { get; set; }

    public int TotalQuestions { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public Level Level { get; set; } = null!;

    public Category Category { get; set; } = null!;

    public Topic? Topic { get; set; }

    public ICollection<SessionAnswer> Answers { get; set; }
        = new List<SessionAnswer>();

    public ICollection<SessionQuestion> SelectedQuestions { get; set; }
        = new List<SessionQuestion>();
}
