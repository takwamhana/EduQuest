using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Repositories;

public interface ITopicRepository : IGenericRepository<Topic>
{
    Task<IReadOnlyList<Topic>> GetByCategoryAsync(int categoryId, bool activeOnly);

    /// <summary>All active topics of active categories, in one query.</summary>
    Task<IReadOnlyList<Topic>> GetAllActiveAsync();

    Task<IReadOnlyList<TopicListItem>> GetListAsync(int? categoryId);

    Task<bool> NameExistsAsync(int categoryId, string name, int? excludeTopicId = null);

    Task<int> CountQuestionsAsync(int topicId);

    Task<int> CountSkillsAsync(int topicId);
}
