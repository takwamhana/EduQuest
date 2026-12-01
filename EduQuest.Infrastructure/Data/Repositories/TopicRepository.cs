using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Repositories;

public class TopicRepository : GenericRepository<Topic>, ITopicRepository
{
    public TopicRepository(EduQuestDbContext context)
        : base(context)
    {
    }

    public async Task<IReadOnlyList<Topic>> GetByCategoryAsync(int categoryId, bool activeOnly)
    {
        return await _dbSet
            .AsNoTracking()
            .Where(topic => topic.CategoryId == categoryId && (!activeOnly || topic.IsActive))
            .OrderBy(topic => topic.Name)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Topic>> GetAllActiveAsync()
    {
        return await _dbSet
            .AsNoTracking()
            .Where(topic => topic.IsActive && topic.Category.IsActive)
            .OrderBy(topic => topic.Name)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<TopicListItem>> GetListAsync(int? categoryId)
    {
        return await _dbSet
            .AsNoTracking()
            .Where(topic => categoryId == null || topic.CategoryId == categoryId)
            .OrderBy(topic => topic.Category.Name)
            .ThenBy(topic => topic.Name)
            .Select(topic => new TopicListItem(
                topic.Id,
                topic.Name,
                topic.Description,
                topic.CategoryId,
                topic.Category.Name,
                topic.IsActive,
                topic.Questions.Count,
                topic.ZoneName,
                topic.Landmark,
                topic.DisplayOrder,
                topic.RequiredPlayerLevel,
                topic.Skills.Count))
            .ToListAsync();
    }

    public Task<bool> NameExistsAsync(int categoryId, string name, int? excludeTopicId = null)
    {
        return _dbSet.AnyAsync(topic => topic.CategoryId == categoryId
                                        && topic.Name == name
                                        && (excludeTopicId == null || topic.Id != excludeTopicId));
    }

    public Task<int> CountQuestionsAsync(int topicId)
    {
        return _context.Questions.CountAsync(question => question.TopicId == topicId);
    }

    public Task<int> CountSkillsAsync(int topicId)
    {
        return _context.Skills.CountAsync(skill => skill.TopicId == topicId);
    }
}
