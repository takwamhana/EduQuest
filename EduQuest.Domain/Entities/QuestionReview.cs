namespace EduQuest.Domain.Entities;

/// <summary>
/// Spaced-repetition state of one question for one student. Created on the first mistake.
/// </summary>
public class QuestionReview
{
    public int Id { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public int QuestionId { get; set; }
    public DateTime NextReviewDate { get; set; }
    public int ConsecutiveCorrectAnswers { get; set; }
    public int ReviewIntervalDays { get; set; } = 1;
    public bool IsMastered { get; set; }
    public int MistakeCount { get; set; }
    public DateTime? LastAttemptAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Question Question { get; set; } = null!;
}
