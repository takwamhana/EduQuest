
using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Models;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Repositories;

public class LevelRepository
    : GenericRepository<Level>, ILevelRepository
{
    public LevelRepository(EduQuestDbContext context)
        : base(context)
    {
    }

    public async Task<Level?> GetByLevelNumberAsync(int levelNumber)
    {
        return await _dbSet.FirstOrDefaultAsync(
            l => l.LevelNumber == levelNumber
        );
    }

    public async Task<IReadOnlyList<LevelListItem>> GetListAsync()
    {
        return await _dbSet
            .AsNoTracking()
            .OrderBy(level => level.LevelNumber)
            .Select(level => new LevelListItem(level.Id, level.Name, level.LevelNumber, level.RequiredScore, level.Questions.Count))
            .ToListAsync();
    }

    public async Task<bool> IsInUseAsync(int levelId)
    {
        return await _context.Questions.AnyAsync(question => question.LevelId == levelId)
               || await _context.GameSessions.AnyAsync(session => session.LevelId == levelId);
    }

    public Task<Level?> GetNextHarderAsync(int levelNumber)
    {
        return _dbSet
            .AsNoTracking()
            .Where(level => level.LevelNumber > levelNumber)
            .OrderBy(level => level.LevelNumber)
            .FirstOrDefaultAsync();
    }
}
