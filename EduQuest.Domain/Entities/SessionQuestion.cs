namespace EduQuest.Domain.Entities;

/// <summary>
/// A question selected for a game session. Persisting the selection, its order and the option
/// order guarantees that a refresh never reshuffles or replaces the questions of a session.
/// </summary>
public class SessionQuestion
{
    public int Id { get; set; }
    public int GameSessionId { get; set; }
    public int QuestionId { get; set; }
    public int QuestionOrder { get; set; }

    /// <summary>Comma-separated AnswerOption ids in the order they are displayed.</summary>
    public string OptionOrder { get; set; } = string.Empty;

    public GameSession GameSession { get; set; } = null!;
    public Question Question { get; set; } = null!;
}
