using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Services;

public interface ICategoryService
{
    Task<IEnumerable<Category>> GetAllCategoriesAsync();

    Task<IReadOnlyList<Category>> GetActiveCategoriesAsync();

    Task<Category?> GetCategoryByIdAsync(int id);

    Task<Category?> GetCategoryByNameAsync(string name);

    // Administration (require the Admin role)

    Task<IReadOnlyList<CategoryListItem>> GetCategoryListAsync();

    Task<int> AddCategoryAsync(Category category);

    Task UpdateCategoryAsync(Category category);

    Task<DeleteResult> DeleteCategoryAsync(int id);
}
