
using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

public class CategoryService : ICategoryService
{
    private readonly ICategoryRepository _categoryRepository;
    private readonly ICurrentUserService _currentUser;

    public CategoryService(ICategoryRepository categoryRepository, ICurrentUserService currentUser)
    {
        _categoryRepository = categoryRepository;
        _currentUser = currentUser;
    }

    public Task<IEnumerable<Category>> GetAllCategoriesAsync()
    {
        return _categoryRepository.GetAllAsync();
    }

    public async Task<IReadOnlyList<Category>> GetActiveCategoriesAsync()
    {
        return (await _categoryRepository.GetAllAsync())
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .ToList();
    }

    public Task<Category?> GetCategoryByIdAsync(int id)
    {
        return _categoryRepository.GetByIdAsync(id);
    }

    public Task<Category?> GetCategoryByNameAsync(string name)
    {
        return _categoryRepository.GetByNameAsync(name);
    }

    public async Task<IReadOnlyList<CategoryListItem>> GetCategoryListAsync()
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        return await _categoryRepository.GetListAsync();
    }

    public async Task<int> AddCategoryAsync(Category category)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        Normalize(category);
        await ValidateAsync(category, null);

        var entity = new Category
        {
            Name = category.Name,
            Description = category.Description,
            Icon = category.Icon,
            ImageUrl = category.ImageUrl,
            IsActive = category.IsActive,
            WorldName = category.WorldName,
            Theme = category.Theme,
            Color = category.Color,
            DisplayOrder = category.DisplayOrder
        };

        await _categoryRepository.AddAsync(entity);
        await _categoryRepository.SaveChangesAsync();
        return entity.Id;
    }

    public async Task UpdateCategoryAsync(Category category)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        Normalize(category);
        await ValidateAsync(category, category.Id);

        var entity = await _categoryRepository.GetByIdAsync(category.Id)
            ?? throw new KeyNotFoundException("Category not found.");

        entity.Name = category.Name;
        entity.Description = category.Description;
        entity.Icon = category.Icon;
        entity.ImageUrl = category.ImageUrl;
        entity.IsActive = category.IsActive;
        entity.WorldName = category.WorldName;
        entity.Theme = category.Theme;
        entity.Color = category.Color;
        entity.DisplayOrder = category.DisplayOrder;
        await _categoryRepository.SaveChangesAsync();
    }

    public async Task<DeleteResult> DeleteCategoryAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var category = await _categoryRepository.GetByIdAsync(id);
        if (category is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "Category not found.");
        }

        if (await _categoryRepository.HasQuestionsOrSessionsAsync(id))
        {
            return new DeleteResult(DeleteOutcome.Blocked,
                "This category has questions or game history. Deactivate it instead to hide it from students.");
        }

        _categoryRepository.Delete(category);
        await _categoryRepository.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, $"Category '{category.Name}' deleted.");
    }

    private static void Normalize(Category category)
    {
        category.Name = category.Name?.Trim() ?? string.Empty;
        category.Description = category.Description?.Trim() ?? string.Empty;
        category.Icon = string.IsNullOrWhiteSpace(category.Icon) ? "🎮" : category.Icon.Trim();
        category.ImageUrl = string.IsNullOrWhiteSpace(category.ImageUrl) ? null : category.ImageUrl.Trim();
        category.WorldName = category.WorldName?.Trim() ?? string.Empty;
        category.Theme = string.IsNullOrWhiteSpace(category.Theme) ? AdventureArt.DefaultTheme : category.Theme.Trim();
        category.Color = string.IsNullOrWhiteSpace(category.Color) ? "#7c5cff" : category.Color.Trim().ToLowerInvariant();
    }

    private async Task ValidateAsync(Category category, int? existingId)
    {
        if (string.IsNullOrWhiteSpace(category.Name))
            throw new ArgumentException("Category name is required.");
        if (category.Name.Length > 100)
            throw new ArgumentException("Category name is limited to 100 characters.");
        if (category.Description.Length > 500)
            throw new ArgumentException("Description is limited to 500 characters.");
        if (category.Icon.Length > 16)
            throw new ArgumentException("The icon must be a short emoji or symbol.");
        if (category.WorldName.Length > 100)
            throw new ArgumentException("The world name is limited to 100 characters.");
        if (!AdventureArt.WorldThemes.Contains(category.Theme))
            throw new ArgumentException("Choose one of the available world themes.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(category.Color, "^#[0-9a-f]{6}$"))
            throw new ArgumentException("The world colour must be a #rrggbb value.");
        if (await _categoryRepository.NameExistsAsync(category.Name, existingId))
            throw new ArgumentException($"A category named '{category.Name}' already exists.");
    }
}
