
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Repositories;

public interface ICategoryRepository : IGenericRepository<Category>
{
    Task<Category?> GetByNameAsync(string name);

    Task<IReadOnlyList<CategoryListItem>> GetListAsync();

    Task<bool> NameExistsAsync(string name, int? excludeCategoryId = null);

    Task<bool> HasQuestionsOrSessionsAsync(int categoryId);
}
