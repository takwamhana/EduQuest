using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Repositories;

public class QuestionRepository
    : GenericRepository<Question>, IQuestionRepository
{
    public QuestionRepository(EduQuestDbContext context)
        : base(context)
    {
    }

    public async Task<IEnumerable<Question>> GetByCategoryAsync(int categoryId)
    {
        return await _dbSet
            .AsNoTracking()
            .Where(q => q.CategoryId == categoryId)
            .ToListAsync();
    }

    public async Task<IEnumerable<Question>> GetByLevelAsync(int levelId)
    {
        return await _dbSet
            .AsNoTracking()
            .Where(q => q.LevelId == levelId)
            .ToListAsync();
    }

    public async Task<IEnumerable<Question>> GetQuestionsWithOptionsAsync(int categoryId, int levelId)
    {
        return await _dbSet
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => q.CategoryId == categoryId && q.LevelId == levelId && q.IsActive)
            .ToListAsync();
    }

    public Task<Question?> GetQuestionWithOptionsAsync(int questionId)
    {
        return _dbSet
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == questionId);
    }

    public async Task<IReadOnlyList<int>> GetPlayableQuestionIdsAsync(int categoryId, int levelId, int? topicId, IReadOnlyCollection<int>? allowedTopicIds = null)
    {
        var query = PlayableQuery().Where(q => q.CategoryId == categoryId && q.LevelId == levelId);
        if (topicId.HasValue)
        {
            query = query.Where(q => q.TopicId == topicId);
        }
        else if (allowedTopicIds is not null)
        {
            var allowed = allowedTopicIds.ToArray();
            query = query.Where(q => q.TopicId != null && allowed.Contains(q.TopicId.Value));
        }

        return await query.Select(q => q.Id).ToListAsync();
    }

    public async Task<IReadOnlyList<int>> GetPlayableQuestionIdsForSkillsAsync(IReadOnlyCollection<(int TopicId, int LevelId)> skills)
    {
        if (skills.Count == 0)
        {
            return Array.Empty<int>();
        }

        var topicIds = skills.Select(skill => skill.TopicId).Distinct().ToArray();
        var levelIds = skills.Select(skill => skill.LevelId).Distinct().ToArray();
        var wanted = skills.ToHashSet();

        // Narrow in SQL by topics and levels, then keep the exact (topic, level) pairs.
        var rows = await PlayableQuery()
            .Where(q => q.TopicId != null && topicIds.Contains(q.TopicId.Value) && levelIds.Contains(q.LevelId))
            .Select(q => new { q.Id, TopicId = q.TopicId!.Value, q.LevelId })
            .ToListAsync();

        return rows.Where(row => wanted.Contains((row.TopicId, row.LevelId))).Select(row => row.Id).ToList();
    }

    public async Task<IReadOnlyList<Question>> GetWithOptionsByIdsAsync(IReadOnlyCollection<int> questionIds)
    {
        if (questionIds.Count == 0)
        {
            return Array.Empty<Question>();
        }

        return await _dbSet
            .AsNoTracking()
            .Include(q => q.Options)
            .Where(q => questionIds.Contains(q.Id))
            .ToListAsync();
    }

    public async Task<PagedResult<QuestionListItem>> SearchAsync(QuestionFilter filter)
    {
        var query = _dbSet.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(q => q.Text.Contains(term) || q.Explanation.Contains(term));
        }

        if (filter.CategoryId.HasValue) query = query.Where(q => q.CategoryId == filter.CategoryId);
        if (filter.TopicId.HasValue) query = query.Where(q => q.TopicId == filter.TopicId);
        if (filter.LevelId.HasValue) query = query.Where(q => q.LevelId == filter.LevelId);
        if (filter.IsActive.HasValue) query = query.Where(q => q.IsActive == filter.IsActive);

        var total = await query.CountAsync();
        var items = await query
            .OrderBy(q => q.Category.Name)
            .ThenBy(q => q.Topic != null ? q.Topic.Name : string.Empty)
            .ThenBy(q => q.Level.LevelNumber)
            .ThenBy(q => q.Id)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .Select(q => new QuestionListItem(
                q.Id,
                q.Text,
                q.Category.Name,
                q.Topic != null ? q.Topic.Name : null,
                q.Level.Name,
                q.Points,
                q.Options.Count,
                q.IsActive,
                q.Explanation != string.Empty,
                q.SessionAnswers.Count))
            .ToListAsync();

        return new PagedResult<QuestionListItem>(items, filter.Page, filter.PageSize, total);
    }

    public Task<bool> IsUsedInGamesAsync(int questionId)
    {
        return _context.SessionQuestions.AnyAsync(selection => selection.QuestionId == questionId);
    }

    public async Task<IReadOnlySet<int>> GetUsedOptionIdsAsync(int questionId)
    {
        var ids = await _context.SessionAnswers
            .AsNoTracking()
            .Where(answer => answer.QuestionId == questionId)
            .Select(answer => answer.SelectedOptionId)
            .Distinct()
            .ToListAsync();
        return ids.ToHashSet();
    }

    public Task<bool> ExistsAsync(int categoryId, int levelId, string text, int? excludeQuestionId = null)
    {
        return _dbSet.AnyAsync(q => q.CategoryId == categoryId
                                    && q.LevelId == levelId
                                    && q.Text == text
                                    && (excludeQuestionId == null || q.Id != excludeQuestionId));
    }

    public async Task<IReadOnlyDictionary<(int? TopicId, int LevelId), int>> CountPlayableByTopicAndLevelAsync(int categoryId)
    {
        var rows = await PlayableQuery()
            .Where(q => q.CategoryId == categoryId)
            .GroupBy(q => new { q.TopicId, q.LevelId })
            .Select(group => new { group.Key.TopicId, group.Key.LevelId, Count = group.Count() })
            .ToListAsync();

        return rows.ToDictionary(row => (row.TopicId, row.LevelId), row => row.Count);
    }

    /// <summary>Active questions with at least two options and exactly one correct option.</summary>
    private IQueryable<Question> PlayableQuery() =>
        _dbSet.AsNoTracking()
            .Where(q => q.IsActive
                        && q.Options.Count >= 2
                        && q.Options.Count(option => option.IsCorrect) == 1
                        && (q.TopicId == null || q.Topic!.IsActive));
}
