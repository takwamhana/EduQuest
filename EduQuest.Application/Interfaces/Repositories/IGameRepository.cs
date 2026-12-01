using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Repositories;

public interface IGameRepository
{
    /// <summary>Loads a session with its category, level, topic and answers.</summary>
    Task<GameSession?> GetSessionAsync(int sessionId);

    /// <summary>The most recent unfinished mission session matching the criteria, started after the given time.</summary>
    Task<GameSession?> FindResumableSessionAsync(string playerId, int categoryId, int levelId, int? topicId, DateTime startedAfterUtc);

    /// <summary>Creates the session and its question selection in a single transaction.</summary>
    Task<GameSession> CreateSessionAsync(GameSession session, IReadOnlyList<SessionQuestion> selections);

    /// <summary>The persisted selection, in order, with each question's options and topic.</summary>
    Task<IReadOnlyList<SessionQuestion>> GetSelectedQuestionsAsync(int sessionId);

    Task<IReadOnlySet<int>> GetRecentlySeenQuestionIdsAsync(string playerId, int categoryId, int levelId, int maxSessions);

    /// <summary>Questions of the player's most recent sessions, whatever their category or level.</summary>
    Task<IReadOnlySet<int>> GetRecentlySeenQuestionIdsAsync(string playerId, int maxSessions);

    /// <summary>Adds an answer. Returns false if the question was already answered in this session.</summary>
    Task<bool> TryAddAnswerAsync(SessionAnswer answer);

    /// <summary>Stores the option removed by a hint. Returns false if the question already has a hint.</summary>
    Task<bool> TrySetHintAsync(int sessionQuestionId, int removedOptionId);

    Task UpdateSessionAsync(GameSession session);

    /// <summary>Best success rate (%) of the player's other completed missions for the same category and level.</summary>
    Task<int?> GetBestPreviousPercentAsync(string playerId, int categoryId, int levelId, int excludeSessionId);

    Task<IReadOnlyList<GameSession>> GetHistoryAsync(string playerId, int take);

    /// <summary>Boss battle id of each given boss session.</summary>
    Task<IReadOnlyDictionary<int, int>> GetBossBattleIdsAsync(IReadOnlyCollection<int> sessionIds);
}
