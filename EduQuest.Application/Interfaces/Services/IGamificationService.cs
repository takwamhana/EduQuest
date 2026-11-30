using EduQuest.Application.Models;

namespace EduQuest.Application.Interfaces.Services;

public interface IGamificationService
{
    /// <summary>Awards XP, updates the streak, checks quests and badges. Idempotent per session.</summary>
    Task<RewardSummary> OnGameCompletedAsync(string playerId, int sessionId);

    /// <summary>Rewards a revision answer. XP is only granted for correct answers to due questions.</summary>
    Task<RewardSummary> OnRevisionAnsweredAsync(string playerId, int revisionAttemptId, bool isCorrect, bool wasDue);

    Task<PlayerProgressView> GetProgressAsync(string playerId);

    Task<IReadOnlyList<BadgeView>> GetBadgesAsync(string playerId);

    Task<IReadOnlyList<DailyQuestView>> GetDailyQuestsAsync(string playerId);

    /// <summary>Total XP the player earned directly from a game session (completion, answers and bonuses).</summary>
    Task<int> GetXpForSessionAsync(string playerId, int sessionId);
}
