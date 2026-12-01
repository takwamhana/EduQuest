
using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Repositories;

public class CategoryRepository
    : GenericRepository<Category>, ICategoryRepository
{
    public CategoryRepository(EduQuestDbContext context)
        : base(context)
    {
    }

    public async Task<Category?> GetByNameAsync(string name)
    {
        return await _dbSet.FirstOrDefaultAsync(
            c => c.Name == name
        );
    }

    public async Task<IReadOnlyList<CategoryListItem>> GetListAsync()
    {
        return await _dbSet
            .AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new CategoryListItem(
                category.Id,
                category.Name,
                category.Description,
                category.Icon,
                category.IsActive,
                category.Topics.Count,
                category.Questions.Count,
                category.WorldName,
                category.Theme,
                category.Color,
                category.DisplayOrder))
            .ToListAsync();
    }

    public Task<bool> NameExistsAsync(string name, int? excludeCategoryId = null)
    {
        return _dbSet.AnyAsync(category => category.Name == name
                                           && (excludeCategoryId == null || category.Id != excludeCategoryId));
    }

    public async Task<bool> HasQuestionsOrSessionsAsync(int categoryId)
    {
        return await _context.Questions.AnyAsync(question => question.CategoryId == categoryId)
               || await _context.GameSessions.AnyAsync(session => session.CategoryId == categoryId);
    }
}
