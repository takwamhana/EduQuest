using EduQuest.Application.Models;

namespace EduQuest.Application.Interfaces.Services;

public interface IRevisionService
{
    /// <summary>Updates the spaced-repetition schedule after a game answer.</summary>
    Task RecordGameAttemptAsync(string playerId, int questionId, bool isCorrect);

    Task<RevisionRoomView> GetRevisionRoomAsync(string playerId);

    /// <summary>The next question due for revision (options shuffled, no correct answer exposed).</summary>
    Task<RevisionPracticeQuestion?> GetNextDueQuestionAsync(string playerId, IReadOnlyCollection<int>? skipReviewIds = null);

    /// <summary>A specific review of the player, even if it is not due yet (early practice earns no XP).</summary>
    Task<RevisionPracticeQuestion?> GetPracticeQuestionAsync(string playerId, int reviewId);

    Task<RevisionAnswerResult> SubmitRevisionAnswerAsync(string playerId, int reviewId, int selectedOptionId);

    Task<int> CountDueAsync(string playerId);
}
