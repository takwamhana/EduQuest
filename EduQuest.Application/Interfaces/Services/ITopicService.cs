using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Services;

public interface ITopicService
{
    Task<IReadOnlyList<Topic>> GetActiveTopicsAsync(int categoryId);

    /// <summary>Active topic names grouped by category id.</summary>
    Task<IReadOnlyDictionary<int, IReadOnlyList<Topic>>> GetActiveTopicsByCategoryAsync();

    Task<Topic?> GetTopicByIdAsync(int id);

    /// <summary>Playable question counts per (topic, level) for the category page.</summary>
    Task<IReadOnlyDictionary<(int? TopicId, int LevelId), int>> GetPlayableCountsAsync(int categoryId);

    // Administration (require the Admin role)

    Task<IReadOnlyList<TopicListItem>> GetTopicListAsync(int? categoryId);

    Task<IReadOnlyList<Topic>> GetTopicsForCategoryAsync(int categoryId);

    Task<int> AddTopicAsync(Topic topic);

    Task UpdateTopicAsync(Topic topic);

    Task<DeleteResult> DeleteTopicAsync(int id);
}
