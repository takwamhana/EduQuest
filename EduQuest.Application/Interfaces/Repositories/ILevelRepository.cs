
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Repositories;

public interface ILevelRepository : IGenericRepository<Level>
{
    Task<Level?> GetByLevelNumberAsync(int levelNumber);

    Task<IReadOnlyList<LevelListItem>> GetListAsync();

    Task<bool> IsInUseAsync(int levelId);

    Task<Level?> GetNextHarderAsync(int levelNumber);
}
