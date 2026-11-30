namespace EduQuest.Domain.Entities;

public class Question
{
    public int Id { get; set; }

    public string Text { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public int Points { get; set; } = 10;

    public string Explanation { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Foreign Keys
    public int CategoryId { get; set; }

    public int LevelId { get; set; }

    public int? TopicId { get; set; }

    // Navigation Properties
    public Category Category { get; set; } = null!;

    public Level Level { get; set; } = null!;

    public Topic? Topic { get; set; }

    public ICollection<AnswerOption> Options { get; set; }
        = new List<AnswerOption>();

    public ICollection<SessionAnswer> SessionAnswers { get; set; }
        = new List<SessionAnswer>();
}
