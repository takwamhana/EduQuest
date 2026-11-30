
using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

public class LevelService : ILevelService
{
    private readonly ILevelRepository _levelRepository;
    private readonly ICurrentUserService _currentUser;

    public LevelService(ILevelRepository levelRepository, ICurrentUserService currentUser)
    {
        _levelRepository = levelRepository;
        _currentUser = currentUser;
    }

    public async Task<IEnumerable<Level>> GetAllLevelsAsync()
    {
        return (await _levelRepository.GetAllAsync()).OrderBy(level => level.LevelNumber);
    }

    public Task<Level?> GetLevelByIdAsync(int id)
    {
        return _levelRepository.GetByIdAsync(id);
    }

    public Task<Level?> GetLevelByNumberAsync(int levelNumber)
    {
        return _levelRepository.GetByLevelNumberAsync(levelNumber);
    }

    public async Task<IReadOnlyList<LevelListItem>> GetLevelListAsync()
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        return await _levelRepository.GetListAsync();
    }

    public async Task<int> AddLevelAsync(Level level)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        await ValidateAsync(level, null);

        var entity = new Level
        {
            Name = level.Name.Trim(),
            LevelNumber = level.LevelNumber,
            RequiredScore = level.RequiredScore
        };

        await _levelRepository.AddAsync(entity);
        await _levelRepository.SaveChangesAsync();
        return entity.Id;
    }

    public async Task UpdateLevelAsync(Level level)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        await ValidateAsync(level, level.Id);

        var entity = await _levelRepository.GetByIdAsync(level.Id)
            ?? throw new KeyNotFoundException("Level not found.");

        entity.Name = level.Name.Trim();
        entity.LevelNumber = level.LevelNumber;
        entity.RequiredScore = level.RequiredScore;
        await _levelRepository.SaveChangesAsync();
    }

    public async Task<DeleteResult> DeleteLevelAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var level = await _levelRepository.GetByIdAsync(id);
        if (level is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "Level not found.");
        }

        if (await _levelRepository.IsInUseAsync(id))
        {
            return new DeleteResult(DeleteOutcome.Blocked, "This level has questions or game history and cannot be deleted.");
        }

        _levelRepository.Delete(level);
        await _levelRepository.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, $"Level '{level.Name}' deleted.");
    }

    private async Task ValidateAsync(Level level, int? existingId)
    {
        if (string.IsNullOrWhiteSpace(level.Name))
            throw new ArgumentException("Level name is required.");
        if (level.Name.Trim().Length > 50)
            throw new ArgumentException("Level name is limited to 50 characters.");
        if (level.LevelNumber <= 0)
            throw new ArgumentException("Level number must be positive.");
        if (level.RequiredScore < 0)
            throw new ArgumentException("Required score cannot be negative.");

        var sameNumber = await _levelRepository.GetByLevelNumberAsync(level.LevelNumber);
        if (sameNumber is not null && sameNumber.Id != existingId)
            throw new ArgumentException($"Level number {level.LevelNumber} is already used by '{sameNumber.Name}'.");
    }
}
