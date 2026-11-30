using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Services;

public interface ILevelService
{
    Task<IEnumerable<Level>> GetAllLevelsAsync();

    Task<Level?> GetLevelByIdAsync(int id);

    Task<Level?> GetLevelByNumberAsync(int levelNumber);

    // Administration (require the Admin role)

    Task<IReadOnlyList<LevelListItem>> GetLevelListAsync();

    Task<int> AddLevelAsync(Level level);

    Task UpdateLevelAsync(Level level);

    Task<DeleteResult> DeleteLevelAsync(int id);
}
