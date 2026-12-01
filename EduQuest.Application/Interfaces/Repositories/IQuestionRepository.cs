using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Repositories;

public interface IQuestionRepository : IGenericRepository<Question>
{
    Task<IEnumerable<Question>> GetByCategoryAsync(int categoryId);

    Task<IEnumerable<Question>> GetByLevelAsync(int levelId);

    Task<IEnumerable<Question>> GetQuestionsWithOptionsAsync(int categoryId, int levelId);

    Task<Question?> GetQuestionWithOptionsAsync(int questionId);

    /// <summary>Ids of active questions with at least two options and exactly one correct option.</summary>
    /// <param name="allowedTopicIds">When given (and no topic is), only questions of these topics are returned.</param>
    Task<IReadOnlyList<int>> GetPlayableQuestionIdsAsync(int categoryId, int levelId, int? topicId, IReadOnlyCollection<int>? allowedTopicIds = null);

    /// <summary>Ids of playable questions belonging to the given (topic, level) skills.</summary>
    Task<IReadOnlyList<int>> GetPlayableQuestionIdsForSkillsAsync(IReadOnlyCollection<(int TopicId, int LevelId)> skills);

    Task<IReadOnlyList<Question>> GetWithOptionsByIdsAsync(IReadOnlyCollection<int> questionIds);

    Task<PagedResult<QuestionListItem>> SearchAsync(QuestionFilter filter);

    /// <summary>True when the question was selected in any game session (its history must be preserved).</summary>
    Task<bool> IsUsedInGamesAsync(int questionId);

    /// <summary>Option ids of this question that students have selected at least once.</summary>
    Task<IReadOnlySet<int>> GetUsedOptionIdsAsync(int questionId);

    Task<bool> ExistsAsync(int categoryId, int levelId, string text, int? excludeQuestionId = null);

    /// <summary>Number of playable questions per (topic, level) for a category.</summary>
    Task<IReadOnlyDictionary<(int? TopicId, int LevelId), int>> CountPlayableByTopicAndLevelAsync(int categoryId);
}
