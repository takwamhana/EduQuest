using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

public class TopicService : ITopicService
{
    private readonly ITopicRepository _topicRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly IQuestionRepository _questionRepository;
    private readonly ICurrentUserService _currentUser;

    public TopicService(
        ITopicRepository topicRepository,
        ICategoryRepository categoryRepository,
        IQuestionRepository questionRepository,
        ICurrentUserService currentUser)
    {
        _topicRepository = topicRepository;
        _categoryRepository = categoryRepository;
        _questionRepository = questionRepository;
        _currentUser = currentUser;
    }

    public Task<IReadOnlyList<Topic>> GetActiveTopicsAsync(int categoryId) =>
        _topicRepository.GetByCategoryAsync(categoryId, activeOnly: true);

    public async Task<IReadOnlyDictionary<int, IReadOnlyList<Topic>>> GetActiveTopicsByCategoryAsync() =>
        (await _topicRepository.GetAllActiveAsync())
            .GroupBy(topic => topic.CategoryId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Topic>)group.ToList());

    public Task<Topic?> GetTopicByIdAsync(int id) => _topicRepository.GetByIdAsync(id);

    public Task<IReadOnlyDictionary<(int? TopicId, int LevelId), int>> GetPlayableCountsAsync(int categoryId) =>
        _questionRepository.CountPlayableByTopicAndLevelAsync(categoryId);

    public async Task<IReadOnlyList<TopicListItem>> GetTopicListAsync(int? categoryId)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        return await _topicRepository.GetListAsync(categoryId);
    }

    public async Task<IReadOnlyList<Topic>> GetTopicsForCategoryAsync(int categoryId)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        return await _topicRepository.GetByCategoryAsync(categoryId, activeOnly: false);
    }

    public async Task<int> AddTopicAsync(Topic topic)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        await ValidateAsync(topic, null);

        var entity = new Topic
        {
            Name = topic.Name.Trim(),
            Description = topic.Description?.Trim() ?? string.Empty,
            CategoryId = topic.CategoryId,
            IsActive = topic.IsActive,
            ZoneName = topic.ZoneName?.Trim() ?? string.Empty,
            Landmark = topic.Landmark,
            DisplayOrder = topic.DisplayOrder,
            RequiredPlayerLevel = topic.RequiredPlayerLevel
        };

        await _topicRepository.AddAsync(entity);
        await _topicRepository.SaveChangesAsync();
        return entity.Id;
    }

    public async Task UpdateTopicAsync(Topic topic)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var entity = await _topicRepository.GetByIdAsync(topic.Id)
            ?? throw new KeyNotFoundException("Topic not found.");

        if (entity.CategoryId != topic.CategoryId && (await _topicRepository.CountQuestionsAsync(topic.Id) > 0 || await _topicRepository.CountSkillsAsync(topic.Id) > 0))
        {
            throw new ArgumentException("This topic has questions or skills, so it cannot be moved to another category.");
        }

        await ValidateAsync(topic, topic.Id);

        entity.Name = topic.Name.Trim();
        entity.Description = topic.Description?.Trim() ?? string.Empty;
        entity.CategoryId = topic.CategoryId;
        entity.IsActive = topic.IsActive;
        entity.ZoneName = topic.ZoneName?.Trim() ?? string.Empty;
        entity.Landmark = topic.Landmark;
        entity.DisplayOrder = topic.DisplayOrder;
        entity.RequiredPlayerLevel = topic.RequiredPlayerLevel;
        await _topicRepository.SaveChangesAsync();
    }

    public async Task<DeleteResult> DeleteTopicAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var topic = await _topicRepository.GetByIdAsync(id);
        if (topic is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "Topic not found.");
        }

        if (await _topicRepository.CountQuestionsAsync(id) > 0)
        {
            return new DeleteResult(DeleteOutcome.Blocked,
                "This topic still has questions. Deactivate it instead, or move or delete its questions first.");
        }

        if (await _topicRepository.CountSkillsAsync(id) > 0)
        {
            return new DeleteResult(DeleteOutcome.Blocked,
                "This zone still has skills in the skill tree. Delete or move its skills first, or deactivate the topic.");
        }

        _topicRepository.Delete(topic);
        await _topicRepository.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, $"Topic '{topic.Name}' deleted.");
    }

    private async Task ValidateAsync(Topic topic, int? existingId)
    {
        if (string.IsNullOrWhiteSpace(topic.Name))
            throw new ArgumentException("Topic name is required.");
        if (topic.Name.Trim().Length > 100)
            throw new ArgumentException("Topic name is limited to 100 characters.");
        if ((topic.Description?.Length ?? 0) > 500)
            throw new ArgumentException("Description is limited to 500 characters.");
        if ((topic.ZoneName?.Trim().Length ?? 0) > 100)
            throw new ArgumentException("The zone name is limited to 100 characters.");
        if (!AdventureArt.Landmarks.Contains(topic.Landmark))
            throw new ArgumentException("Choose one of the available zone illustrations.");
        if (topic.RequiredPlayerLevel is < 1 or > 50)
            throw new ArgumentException("The required player level must be between 1 and 50.");
        if (await _categoryRepository.GetByIdAsync(topic.CategoryId) is null)
            throw new ArgumentException("Select a valid category.");
        if (await _topicRepository.NameExistsAsync(topic.CategoryId, topic.Name.Trim(), existingId))
            throw new ArgumentException($"This category already has a topic named '{topic.Name.Trim()}'.");
    }
}
