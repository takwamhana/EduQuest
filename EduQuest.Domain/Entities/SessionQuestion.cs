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

    /// <summary>Wrong option removed by the fox's hint, if the player asked for one.</summary>
    public int? HintRemovedOptionId { get; set; }

    public GameSession GameSession { get; set; } = null!;
    public Question Question { get; set; } = null!;
}
