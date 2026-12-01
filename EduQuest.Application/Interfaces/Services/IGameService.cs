using EduQuest.Application.Models;

namespace EduQuest.Application.Interfaces.Services;

public interface IGameService
{
    /// <summary>
    /// Resumes the player's recent unfinished session for the same category/level/topic, or starts
    /// a new one with a freshly randomised, persisted question selection.
    /// </summary>
    Task<StartGameResult> StartOrResumeAsync(string playerId, int categoryId, int levelId, int? topicId, bool forceNew = false);

    /// <summary>The persisted state of a session. Returns null if it does not belong to the player.</summary>
    Task<GameState?> GetGameStateAsync(int sessionId, string playerId);

    Task<AnswerFeedback> SubmitAnswerAsync(int sessionId, int questionId, int selectedOptionId, string playerId);

    /// <summary>
    /// The fox's hint: removes one wrong option of an unanswered question. Only available after a
    /// first mistake and a limited number of times per mission; the removal is persisted.
    /// </summary>
    Task<GameQuestionView> UseHintAsync(int sessionId, int questionId, string playerId);

    /// <summary>Completes the session (all questions must be answered) and awards rewards once.</summary>
    Task<RewardSummary> CompleteSessionAsync(int sessionId, string playerId);

    Task<GameResultView?> GetResultAsync(int sessionId, string playerId);

    Task<IReadOnlyList<GameHistoryItem>> GetHistoryAsync(string playerId, int take = 50);
}
