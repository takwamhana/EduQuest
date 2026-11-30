using EduQuest.Application.Models;

namespace EduQuest.Application.Interfaces.Services;

/// <summary>Question bank administration. Every method requires the Admin role.</summary>
public interface IQuestionService
{
    Task<PagedResult<QuestionListItem>> SearchAsync(QuestionFilter filter);

    Task<QuestionEditModel?> GetForEditAsync(int id);

    /// <summary>Validates and creates or updates a question with its options. Returns the question id.</summary>
    Task<int> SaveAsync(QuestionEditModel model);

    Task SetActiveAsync(int id, bool isActive);

    /// <summary>Deletes a question that was never answered; otherwise deactivates it to preserve history.</summary>
    Task<DeleteResult> DeleteOrDeactivateAsync(int id);
}
