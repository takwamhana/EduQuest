using System.ComponentModel.DataAnnotations;

namespace EduQuest.Application.Models;

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

public sealed class QuestionFilter
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public int? TopicId { get; set; }
    public int? LevelId { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record QuestionListItem(
    int Id,
    string Text,
    string CategoryName,
    string? TopicName,
    string LevelName,
    int Points,
    int OptionCount,
    bool IsActive,
    bool HasExplanation,
    int TimesAnswered);

public sealed class OptionEditModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Option text is required.")]
    [StringLength(300, ErrorMessage = "Options are limited to 300 characters.")]
    public string Text { get; set; } = string.Empty;
}

public sealed class QuestionEditModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Question text is required.")]
    [StringLength(1000, MinimumLength = 5, ErrorMessage = "Question text must be between 5 and 1000 characters.")]
    public string Text { get; set; } = string.Empty;

    /// <summary>Optional. A site-relative path (/images/...) or an http(s) URL; validated by QuestionService.</summary>
    [StringLength(500)]
    public string? ImageUrl { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a category.")]
    public int CategoryId { get; set; }

    public int? TopicId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a level.")]
    public int LevelId { get; set; }

    [Range(1, 100, ErrorMessage = "Points must be between 1 and 100.")]
    public int Points { get; set; } = 10;

    [Required(ErrorMessage = "An explanation helps students learn from mistakes.")]
    [StringLength(2000, ErrorMessage = "Explanations are limited to 2000 characters.")]
    public string Explanation { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public List<OptionEditModel> Options { get; set; } = new();

    /// <summary>Index in <see cref="Options"/> of the correct answer.</summary>
    public int CorrectOptionIndex { get; set; }
}

public enum DeleteOutcome
{
    Deleted,
    Deactivated,
    NotFound,
    Blocked
}

public sealed record DeleteResult(DeleteOutcome Outcome, string Message);

public sealed record ImportReport(int CategoriesCreated, int TopicsCreated, int QuestionsImported, int QuestionsSkipped, IReadOnlyList<string> Errors);

public sealed record TopicListItem(int Id, string Name, string Description, int CategoryId, string CategoryName, bool IsActive, int QuestionCount,
    string ZoneName = "", string Landmark = "village", int DisplayOrder = 0, int RequiredPlayerLevel = 1, int SkillCount = 0);

public sealed record CategoryListItem(int Id, string Name, string Description, string Icon, bool IsActive, int TopicCount, int QuestionCount,
    string WorldName = "", string Theme = "kingdom", string Color = "#7c5cff", int DisplayOrder = 0);

public sealed record LevelListItem(int Id, string Name, int LevelNumber, int RequiredScore, int QuestionCount);

public sealed record UserListItem(
    string Id,
    string UserName,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    DateTime CreatedAt,
    bool IsLocked,
    int GamesCompleted,
    int XpPoints);
