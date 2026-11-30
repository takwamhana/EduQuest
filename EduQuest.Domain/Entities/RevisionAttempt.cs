namespace EduQuest.Domain.Entities;

/// <summary>An answer given in the Revision Room (outside a game session).</summary>
public class RevisionAttempt
{
    public int Id { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public int QuestionId { get; set; }
    public int SelectedOptionId { get; set; }
    public bool IsCorrect { get; set; }
    public bool WasDue { get; set; }
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
    public Question Question { get; set; } = null!;
}
