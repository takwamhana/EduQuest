using System.Text.RegularExpressions;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>The player's fox: stage, name and equipped accessories (ownership verified server-side).</summary>
public partial class CompanionService : ICompanionService
{
    private readonly EduQuestDbContext _context;
    private readonly IProgressionService _progression;
    private readonly IGamificationService _gamification;
    private readonly ProgressionSettings _settings;

    public CompanionService(EduQuestDbContext context, IProgressionService progression, IGamificationService gamification, ProgressionSettings settings)
    {
        _context = context;
        _progression = progression;
        _gamification = gamification;
        _settings = settings;
    }

    public async Task<CompanionView> GetCompanionAsync(string playerId)
    {
        RequirePlayer(playerId);

        var companion = await _context.PlayerCompanions.AsNoTracking().FirstOrDefaultAsync(item => item.PlayerId == playerId);
        if (companion is null)
        {
            // First meeting: evaluate what the player already achieved before the fox existed.
            await _gamification.SyncProgressAsync(playerId);
            companion = await _context.PlayerCompanions.AsNoTracking().FirstOrDefaultAsync(item => item.PlayerId == playerId)
                        ?? new PlayerCompanion { PlayerId = playerId };
        }

        var snapshot = await _progression.GetSnapshotAsync(playerId);
        var metrics = CompanionRules.Metrics(snapshot, companion.Stage);
        var owned = (await _context.PlayerRewards.AsNoTracking()
                .Where(item => item.PlayerId == playerId && item.Kind == RewardKind.AccessoryUnlocked)
                .Select(item => item.ReferenceId)
                .ToListAsync())
            .ToHashSet();
        var bossNames = await _context.Bosses.AsNoTracking().ToDictionaryAsync(boss => boss.Id, boss => boss.Name);
        var equipped = new HashSet<int?> { companion.HatId, companion.ScarfId, companion.EffectId, companion.FurId };

        var accessories = (await _context.CompanionAccessories.AsNoTracking()
                .Where(item => item.IsActive || owned.Contains(item.Id))
                .OrderBy(item => item.Slot).ThenBy(item => item.DisplayOrder)
                .ToListAsync())
            .Select(item => new AccessoryView
            {
                Id = item.Id,
                Code = item.Code,
                Name = item.Name,
                Description = item.Description,
                Slot = item.Slot,
                Art = item.Art,
                Unlocked = owned.Contains(item.Id),
                Equipped = owned.Contains(item.Id) && equipped.Contains(item.Id),
                UnlockHint = CompanionRules.UnlockHint(item, item.BossId is { } id ? bossNames.GetValueOrDefault(id) : null),
                Progress = Math.Min(CompanionRules.AccessoryProgress(item, metrics), CompanionRules.AccessoryTarget(item)),
                Target = CompanionRules.AccessoryTarget(item)
            })
            .ToList();

        var next = CompanionRules.NextStage(companion.Stage);
        return new CompanionView
        {
            Name = companion.Name,
            Stage = companion.Stage,
            StageInfo = CompanionRules.Info(companion.Stage),
            NextStage = next is { } stage ? CompanionRules.Info(stage) : null,
            NextStageRequirements = next is { } nextStage ? CompanionRules.Progress(nextStage, metrics, _settings) : Array.Empty<RequirementProgress>(),
            EvolvedAt = companion.EvolvedAt,
            Accessories = accessories
        };
    }

    public async Task RenameAsync(string playerId, string name)
    {
        RequirePlayer(playerId);
        name = Regex.Replace(name?.Trim() ?? string.Empty, @"\s+", " ");
        if (!NamePattern().IsMatch(name))
        {
            throw new ArgumentException("Your fox's name must be 2 to 20 letters (spaces, apostrophes and dashes allowed).");
        }

        var companion = await GetOrCreateAsync(playerId);
        companion.Name = name;
        await _context.SaveChangesAsync();
    }

    public async Task EquipAsync(string playerId, int accessoryId)
    {
        RequirePlayer(playerId);

        var owned = await _context.PlayerRewards.AnyAsync(item =>
            item.PlayerId == playerId && item.Kind == RewardKind.AccessoryUnlocked && item.ReferenceId == accessoryId);
        var accessory = await _context.CompanionAccessories.AsNoTracking().FirstOrDefaultAsync(item => item.Id == accessoryId);
        if (!owned || accessory is null)
        {
            throw new InvalidOperationException("You haven't unlocked this accessory yet.");
        }

        var companion = await GetOrCreateAsync(playerId);
        switch (accessory.Slot)
        {
            case AccessorySlot.Hat: companion.HatId = accessory.Id; break;
            case AccessorySlot.Scarf: companion.ScarfId = accessory.Id; break;
            case AccessorySlot.Effect: companion.EffectId = accessory.Id; break;
            case AccessorySlot.Fur: companion.FurId = accessory.Id; break;
        }

        await _context.SaveChangesAsync();
    }

    public async Task UnequipAsync(string playerId, AccessorySlot slot)
    {
        RequirePlayer(playerId);
        var companion = await GetOrCreateAsync(playerId);
        switch (slot)
        {
            case AccessorySlot.Hat: companion.HatId = null; break;
            case AccessorySlot.Scarf: companion.ScarfId = null; break;
            case AccessorySlot.Effect: companion.EffectId = null; break;
            case AccessorySlot.Fur: companion.FurId = null; break;
        }

        await _context.SaveChangesAsync();
    }

    private async Task<PlayerCompanion> GetOrCreateAsync(string playerId)
    {
        var companion = await _context.PlayerCompanions.FirstOrDefaultAsync(item => item.PlayerId == playerId);
        if (companion is not null)
        {
            return companion;
        }

        companion = new PlayerCompanion { PlayerId = playerId };
        _context.PlayerCompanions.Add(companion);
        if (!await RewardLedger.TrySaveAsync<PlayerCompanion>(_context))
        {
            companion = await _context.PlayerCompanions.FirstAsync(item => item.PlayerId == playerId);
        }
        return companion;
    }

    private static void RequirePlayer(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("A signed-in student is required.");
        }
    }

    [GeneratedRegex(@"^[\p{L}][\p{L}' \-]{0,18}[\p{L}]$")]
    private static partial Regex NamePattern();
}
