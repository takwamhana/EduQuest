using System.ComponentModel.DataAnnotations;
using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

public class QuestionService : IQuestionService
{
    public const int MinOptions = 2;
    public const int MaxOptions = 6;

    private readonly IQuestionRepository _questionRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ILevelRepository _levelRepository;
    private readonly ITopicRepository _topicRepository;
    private readonly ICurrentUserService _currentUser;

    public QuestionService(
        IQuestionRepository questionRepository,
        ICategoryRepository categoryRepository,
        ILevelRepository levelRepository,
        ITopicRepository topicRepository,
        ICurrentUserService currentUser)
    {
        _questionRepository = questionRepository;
        _categoryRepository = categoryRepository;
        _levelRepository = levelRepository;
        _topicRepository = topicRepository;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<QuestionListItem>> SearchAsync(QuestionFilter filter)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        filter.Page = Math.Max(1, filter.Page);
        filter.PageSize = Math.Clamp(filter.PageSize, 5, 100);
        return await _questionRepository.SearchAsync(filter);
    }

    public async Task<QuestionEditModel?> GetForEditAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var question = await _questionRepository.GetQuestionWithOptionsAsync(id);
        if (question is null)
        {
            return null;
        }

        var options = question.Options.OrderBy(option => option.Id).ToList();
        return new QuestionEditModel
        {
            Id = question.Id,
            Text = question.Text,
            ImageUrl = question.ImageUrl,
            CategoryId = question.CategoryId,
            TopicId = question.TopicId,
            LevelId = question.LevelId,
            Points = question.Points,
            Explanation = question.Explanation,
            IsActive = question.IsActive,
            Options = options.Select(option => new OptionEditModel { Id = option.Id, Text = option.Text }).ToList(),
            CorrectOptionIndex = Math.Max(0, options.FindIndex(option => option.IsCorrect))
        };
    }

    public async Task<int> SaveAsync(QuestionEditModel model)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        Normalize(model);
        await ValidateAsync(model);

        if (model.Id == 0)
        {
            var question = new Question
            {
                Text = model.Text,
                ImageUrl = model.ImageUrl,
                CategoryId = model.CategoryId,
                TopicId = model.TopicId,
                LevelId = model.LevelId,
                Points = model.Points,
                Explanation = model.Explanation,
                IsActive = model.IsActive,
                CreatedAt = DateTime.UtcNow,
                Options = model.Options.Select((option, index) => new AnswerOption
                {
                    Text = option.Text,
                    IsCorrect = index == model.CorrectOptionIndex
                }).ToList()
            };

            await _questionRepository.AddAsync(question);
            await _questionRepository.SaveChangesAsync();
            return question.Id;
        }

        var existing = await _questionRepository.GetQuestionWithOptionsAsync(model.Id)
            ?? throw new KeyNotFoundException("Question not found.");

        var keptIds = model.Options.Where(option => option.Id > 0).Select(option => option.Id).ToHashSet();
        var removed = existing.Options.Where(option => !keptIds.Contains(option.Id)).ToList();
        if (removed.Count > 0)
        {
            var used = await _questionRepository.GetUsedOptionIdsAsync(existing.Id);
            var blocked = removed.FirstOrDefault(option => used.Contains(option.Id));
            if (blocked is not null)
            {
                throw new ValidationException(
                    $"The option '{blocked.Text}' was chosen by students in past games and cannot be removed. Edit its text instead.");
            }
        }

        existing.Text = model.Text;
        existing.ImageUrl = model.ImageUrl;
        existing.CategoryId = model.CategoryId;
        existing.TopicId = model.TopicId;
        existing.LevelId = model.LevelId;
        existing.Points = model.Points;
        existing.Explanation = model.Explanation;
        existing.IsActive = model.IsActive;

        foreach (var option in removed)
        {
            existing.Options.Remove(option);
        }

        for (var index = 0; index < model.Options.Count; index++)
        {
            var input = model.Options[index];
            var target = input.Id > 0 ? existing.Options.FirstOrDefault(option => option.Id == input.Id) : null;
            if (target is null)
            {
                target = new AnswerOption();
                existing.Options.Add(target);
            }

            target.Text = input.Text;
            target.IsCorrect = index == model.CorrectOptionIndex;
        }

        await _questionRepository.SaveChangesAsync();
        return existing.Id;
    }

    public async Task SetActiveAsync(int id, bool isActive)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        var question = await _questionRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException("Question not found.");
        question.IsActive = isActive;
        await _questionRepository.SaveChangesAsync();
    }

    public async Task<DeleteResult> DeleteOrDeactivateAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var question = await _questionRepository.GetQuestionWithOptionsAsync(id);
        if (question is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "Question not found.");
        }

        if (await _questionRepository.IsUsedInGamesAsync(id))
        {
            question.IsActive = false;
            await _questionRepository.SaveChangesAsync();
            return new DeleteResult(DeleteOutcome.Deactivated,
                "This question appears in students' game history, so it was deactivated instead of deleted.");
        }

        _questionRepository.Delete(question);
        await _questionRepository.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, "Question deleted.");
    }

    private static void Normalize(QuestionEditModel model)
    {
        model.Text = model.Text?.Trim() ?? string.Empty;
        model.Explanation = model.Explanation?.Trim() ?? string.Empty;
        model.ImageUrl = string.IsNullOrWhiteSpace(model.ImageUrl) ? null : model.ImageUrl.Trim();
        model.TopicId = model.TopicId is > 0 ? model.TopicId : null;
        foreach (var option in model.Options)
        {
            option.Text = option.Text?.Trim() ?? string.Empty;
        }
    }

    private async Task ValidateAsync(QuestionEditModel model)
    {
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), errors, validateAllProperties: true);
        var messages = errors.Select(error => error.ErrorMessage ?? "Invalid value.").ToList();

        if (model.Options.Count is < MinOptions or > MaxOptions)
            messages.Add($"A question needs between {MinOptions} and {MaxOptions} answer options.");
        if (model.Options.Any(option => string.IsNullOrWhiteSpace(option.Text)))
            messages.Add("Every answer option needs text.");
        if (model.Options.Any(option => option.Text.Length > 300))
            messages.Add("Answer options are limited to 300 characters.");
        if (model.Options.Select(option => option.Text.ToLowerInvariant()).Distinct().Count() != model.Options.Count)
            messages.Add("Answer options must all be different.");
        if (model.CorrectOptionIndex < 0 || model.CorrectOptionIndex >= model.Options.Count)
            messages.Add("Mark exactly one option as the correct answer.");
        if (model.ImageUrl is not null && !IsAllowedImageUrl(model.ImageUrl))
            messages.Add("The image must be a site path starting with '/' or an http(s) URL.");

        if (await _categoryRepository.GetByIdAsync(model.CategoryId) is null)
            messages.Add("Select a valid category.");
        if (await _levelRepository.GetByIdAsync(model.LevelId) is null)
            messages.Add("Select a valid level.");
        if (model.TopicId is { } topicId)
        {
            var topic = await _topicRepository.GetByIdAsync(topicId);
            if (topic is null || topic.CategoryId != model.CategoryId)
                messages.Add("The selected topic does not belong to the selected category.");
        }

        if (messages.Count == 0 && await _questionRepository.ExistsAsync(model.CategoryId, model.LevelId, model.Text, model.Id == 0 ? null : model.Id))
            messages.Add("An identical question already exists for this category and level.");

        if (messages.Count > 0)
        {
            throw new ValidationException(string.Join(" ", messages.Distinct()));
        }
    }

    private static bool IsAllowedImageUrl(string url)
    {
        if (url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal))
        {
            return true;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
               (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }
}
