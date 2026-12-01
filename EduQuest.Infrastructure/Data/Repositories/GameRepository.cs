using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Repositories;

public class GameRepository : IGameRepository
{
    private readonly EduQuestDbContext _context;

    public GameRepository(EduQuestDbContext context)
    {
        _context = context;
    }

    public Task<GameSession?> GetSessionAsync(int sessionId)
    {
        return _context.GameSessions
            .Include(session => session.Level)
            .Include(session => session.Category)
            .Include(session => session.Topic)
            .Include(session => session.Answers)
            .FirstOrDefaultAsync(session => session.Id == sessionId);
    }

    public Task<GameSession?> FindResumableSessionAsync(string playerId, int categoryId, int levelId, int? topicId, DateTime startedAfterUtc)
    {
        return _context.GameSessions
            .AsNoTracking()
            .Where(session => session.PlayerId == playerId
                              && session.Mode == GameMode.Mission
                              && session.CategoryId == categoryId
                              && session.LevelId == levelId
                              && session.TopicId == topicId
                              && session.CompletedAt == null
                              && session.StartedAt >= startedAfterUtc
                              && session.SelectedQuestions.Any())
            .OrderByDescending(session => session.StartedAt)
            .FirstOrDefaultAsync();
    }

    public async Task<GameSession> CreateSessionAsync(GameSession session, IReadOnlyList<SessionQuestion> selections)
    {
        foreach (var selection in selections)
        {
            session.SelectedQuestions.Add(selection);
        }

        // Session and selection are inserted by a single SaveChanges call, which EF Core wraps in a transaction.
        await _context.GameSessions.AddAsync(session);
        await _context.SaveChangesAsync();
        return session;
    }

    public async Task<IReadOnlyList<SessionQuestion>> GetSelectedQuestionsAsync(int sessionId)
    {
        return await _context.SessionQuestions
            .AsNoTracking()
            .Include(selection => selection.Question)
                .ThenInclude(question => question.Options)
            .Include(selection => selection.Question)
                .ThenInclude(question => question.Topic)
            .Where(selection => selection.GameSessionId == sessionId)
            .OrderBy(selection => selection.QuestionOrder)
            .AsSplitQuery()
            .ToListAsync();
    }

    public async Task<IReadOnlySet<int>> GetRecentlySeenQuestionIdsAsync(
        string playerId,
        int categoryId,
        int levelId,
        int maxSessions)
    {
        if (maxSessions <= 0)
        {
            return new HashSet<int>();
        }

        var sessionIds = await _context.GameSessions
            .AsNoTracking()
            .Where(session => session.PlayerId == playerId
                              && session.CategoryId == categoryId
                              && session.LevelId == levelId)
            .OrderByDescending(session => session.StartedAt)
            .Take(maxSessions)
            .Select(session => session.Id)
            .ToListAsync();

        var ids = await _context.SessionQuestions
            .AsNoTracking()
            .Where(selection => sessionIds.Contains(selection.GameSessionId))
            .Select(selection => selection.QuestionId)
            .Distinct()
            .ToListAsync();

        return ids.ToHashSet();
    }

    public async Task<IReadOnlySet<int>> GetRecentlySeenQuestionIdsAsync(string playerId, int maxSessions)
    {
        if (maxSessions <= 0)
        {
            return new HashSet<int>();
        }

        var sessionIds = await _context.GameSessions
            .AsNoTracking()
            .Where(session => session.PlayerId == playerId)
            .OrderByDescending(session => session.StartedAt)
            .Take(maxSessions)
            .Select(session => session.Id)
            .ToListAsync();

        var ids = await _context.SessionQuestions
            .AsNoTracking()
            .Where(selection => sessionIds.Contains(selection.GameSessionId))
            .Select(selection => selection.QuestionId)
            .Distinct()
            .ToListAsync();

        return ids.ToHashSet();
    }

    public async Task<bool> TrySetHintAsync(int sessionQuestionId, int removedOptionId)
    {
        // Single conditional UPDATE: two concurrent hint requests cannot both succeed.
        var updated = await _context.SessionQuestions
            .Where(selection => selection.Id == sessionQuestionId && selection.HintRemovedOptionId == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(selection => selection.HintRemovedOptionId, removedOptionId));
        return updated == 1;
    }

    public async Task<bool> TryAddAnswerAsync(SessionAnswer answer)
    {
        var alreadyAnswered = await _context.SessionAnswers
            .AnyAsync(item => item.GameSessionId == answer.GameSessionId && item.QuestionId == answer.QuestionId);
        if (alreadyAnswered)
        {
            return false;
        }

        _context.SessionAnswers.Add(answer);
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            // Unique index (GameSessionId, QuestionId) rejected a concurrent duplicate.
            _context.Entry(answer).State = EntityState.Detached;
            return false;
        }
    }

    public async Task UpdateSessionAsync(GameSession session)
    {
        if (_context.Entry(session).State == EntityState.Detached)
        {
            _context.GameSessions.Update(session);
        }

        await _context.SaveChangesAsync();
    }

    public async Task<int?> GetBestPreviousPercentAsync(string playerId, int categoryId, int levelId, int excludeSessionId)
    {
        var previous = await _context.GameSessions
            .AsNoTracking()
            .Where(session => session.PlayerId == playerId
                              && session.Mode == GameMode.Mission
                              && session.CategoryId == categoryId
                              && session.LevelId == levelId
                              && session.Id != excludeSessionId
                              && session.CompletedAt != null
                              && session.TotalQuestions > 0)
            .Select(session => new { session.CorrectAnswers, session.TotalQuestions })
            .ToListAsync();

        return previous.Count == 0
            ? null
            : previous.Max(session => (int)Math.Round(session.CorrectAnswers * 100.0 / session.TotalQuestions));
    }

    public async Task<IReadOnlyDictionary<int, int>> GetBossBattleIdsAsync(IReadOnlyCollection<int> sessionIds)
    {
        var ids = sessionIds.ToArray();
        return await _context.BossBattles.AsNoTracking()
            .Where(battle => ids.Contains(battle.GameSessionId))
            .ToDictionaryAsync(battle => battle.GameSessionId, battle => battle.Id);
    }

    public async Task<IReadOnlyList<GameSession>> GetHistoryAsync(string playerId, int take)
    {
        return await _context.GameSessions
            .AsNoTracking()
            .Include(session => session.Category)
            .Include(session => session.Level)
            .Include(session => session.Topic)
            .Where(session => session.PlayerId == playerId && session.SelectedQuestions.Any())
            .OrderByDescending(session => session.StartedAt)
            .Take(take)
            .ToListAsync();
    }
}
