
namespace EduQuest.Domain.Entities;

public class SessionAnswer
{
    public int Id { get; set; }

    public int GameSessionId { get; set; }

    public int QuestionId { get; set; }

    public int SelectedOptionId { get; set; }

    public bool IsCorrect { get; set; }

    public DateTime AnsweredAt { get; set; } = DateTime.UtcNow;

    public GameSession GameSession { get; set; } = null!;

    public Question Question { get; set; } = null!;

    public AnswerOption SelectedOption { get; set; } = null!;
}
