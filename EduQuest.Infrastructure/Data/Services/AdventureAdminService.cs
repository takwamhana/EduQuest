using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Domain.Constants;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>Administration of the adventure content. Every method checks the Admin role server-side.</summary>
public class AdventureAdminService : IAdventureAdminService
{
    private readonly EduQuestDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public AdventureAdminService(EduQuestDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    // ------------------------------------------------------------------------------------------
    // Skills

    public async Task<IReadOnlyList<SkillAdminItem>> GetSkillsAsync(int? categoryId)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var query = _context.Skills.AsNoTracking();
        if (categoryId.HasValue)
        {
            query = query.Where(skill => skill.Topic.CategoryId == categoryId);
        }

        var rows = await query
            .Select(skill => new
            {
                skill.Id,
                skill.Name,
                skill.Description,
                skill.Topic.CategoryId,
                Category = skill.Topic.Category.WorldName != "" ? skill.Topic.Category.WorldName : skill.Topic.Category.Name,
                skill.TopicId,
                Zone = skill.Topic.ZoneName != "" ? skill.Topic.ZoneName : skill.Topic.Name,
                TopicOrder = skill.Topic.DisplayOrder,
                skill.LevelId,
                LevelName = skill.Level.Name,
                skill.Level.LevelNumber,
                skill.MasteryThreshold,
                skill.IsActive,
                Prerequisites = skill.Prerequisites.Select(link => new { link.PrerequisiteSkillId, link.PrerequisiteSkill.Name }).ToList()
            })
            .ToListAsync();

        var questionCounts = await CountQuestionsBySkillAsync();
        var mastered = await _context.PlayerRewards.AsNoTracking()
            .Where(reward => reward.Kind == RewardKind.SkillMastered)
            .GroupBy(reward => reward.ReferenceId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);

        return rows
            .OrderBy(row => row.Category).ThenBy(row => row.TopicOrder).ThenBy(row => row.LevelNumber)
            .Select(row => new SkillAdminItem(
                row.Id, row.Name, row.Description, row.CategoryId, row.Category, row.TopicId, row.Zone,
                row.LevelId, row.LevelName, row.LevelNumber, row.MasteryThreshold, row.IsActive,
                row.Prerequisites.Select(item => item.PrerequisiteSkillId).ToList(),
                row.Prerequisites.Select(item => item.Name).ToList(),
                questionCounts.GetValueOrDefault((row.TopicId, row.LevelId)),
                mastered.GetValueOrDefault(row.Id)))
            .ToList();
    }

    public async Task<SkillEditModel?> GetSkillAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        var skill = await _context.Skills.AsNoTracking().Include(item => item.Prerequisites).FirstOrDefaultAsync(item => item.Id == id);
        return skill is null ? null : new SkillEditModel
        {
            Id = skill.Id,
            Name = skill.Name,
            Description = skill.Description,
            TopicId = skill.TopicId,
            LevelId = skill.LevelId,
            MasteryThreshold = skill.MasteryThreshold,
            IsActive = skill.IsActive,
            PrerequisiteIds = skill.Prerequisites.Select(link => link.PrerequisiteSkillId).ToList()
        };
    }

    public async Task<int> SaveSkillAsync(SkillEditModel model)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var name = Clean(model.Name, 100, "Give the skill a name.");
        var description = Clean(model.Description, 500, "Describe what the student learns.");
        if (model.MasteryThreshold is < 50 or > 100)
        {
            throw new ArgumentException("The mastery threshold must be between 50 and 100 %.");
        }

        var topic = await _context.Topics.AsNoTracking().FirstOrDefaultAsync(item => item.Id == model.TopicId)
            ?? throw new ArgumentException("Select an existing zone (topic).");
        if (!await _context.Levels.AnyAsync(level => level.Id == model.LevelId))
        {
            throw new ArgumentException("Select an existing level.");
        }

        if (await _context.Skills.AnyAsync(skill => skill.TopicId == model.TopicId && skill.LevelId == model.LevelId && skill.Id != model.Id))
        {
            throw new ArgumentException("This zone already has a skill at this level. Each zone has one skill per level.");
        }

        var prerequisites = model.PrerequisiteIds.Distinct().Where(id => id != model.Id).ToList();
        var existingIds = await _context.Skills.Where(skill => prerequisites.Contains(skill.Id)).Select(skill => skill.Id).ToListAsync();
        if (existingIds.Count != prerequisites.Count)
        {
            throw new ArgumentException("A selected prerequisite no longer exists.");
        }

        if (model.Id != 0 && await CreatesCycleAsync(model.Id, prerequisites))
        {
            throw new ArgumentException("These prerequisites would create a loop (a skill would end up requiring itself).");
        }

        Skill skill;
        if (model.Id == 0)
        {
            skill = new Skill { CreatedAt = DateTime.UtcNow };
            _context.Skills.Add(skill);
        }
        else
        {
            skill = await _context.Skills.Include(item => item.Prerequisites).FirstOrDefaultAsync(item => item.Id == model.Id)
                ?? throw new ArgumentException("This skill no longer exists.");
        }

        skill.Name = name;
        skill.Description = description;
        skill.TopicId = topic.Id;
        skill.LevelId = model.LevelId;
        skill.MasteryThreshold = model.MasteryThreshold;
        skill.IsActive = model.IsActive;

        skill.Prerequisites.Clear();
        foreach (var prerequisiteId in prerequisites)
        {
            skill.Prerequisites.Add(new SkillPrerequisite { PrerequisiteSkillId = prerequisiteId });
        }

        await _context.SaveChangesAsync();
        return skill.Id;
    }

    public async Task<DeleteResult> DeleteSkillAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var skill = await _context.Skills.FirstOrDefaultAsync(item => item.Id == id);
        if (skill is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "This skill no longer exists.");
        }

        var dependents = await _context.SkillPrerequisites.Where(link => link.PrerequisiteSkillId == id).Select(link => link.Skill.Name).ToListAsync();
        if (dependents.Count > 0)
        {
            return new DeleteResult(DeleteOutcome.Blocked, $"Other skills require it: {string.Join(", ", dependents)}. Remove it from their prerequisites first.");
        }

        var bosses = await _context.BossSkills.Where(link => link.SkillId == id).Select(link => link.Boss.Name).ToListAsync();
        if (bosses.Count > 0)
        {
            return new DeleteResult(DeleteOutcome.Blocked, $"Bosses use it: {string.Join(", ", bosses)}. Remove it from these bosses first.");
        }

        if (await _context.PlayerRewards.AnyAsync(reward => reward.Kind == RewardKind.SkillMastered && reward.ReferenceId == id))
        {
            skill.IsActive = false;
            await _context.SaveChangesAsync();
            return new DeleteResult(DeleteOutcome.Deactivated, "Students have already mastered this skill, so it was deactivated to keep their progress history.");
        }

        _context.Skills.Remove(skill);
        await _context.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, "The skill was deleted.");
    }

    private async Task<bool> CreatesCycleAsync(int skillId, IReadOnlyCollection<int> newPrerequisites)
    {
        var graph = (await _context.SkillPrerequisites.AsNoTracking()
                .Where(link => link.SkillId != skillId)
                .Select(link => new { link.SkillId, link.PrerequisiteSkillId })
                .ToListAsync())
            .GroupBy(link => link.SkillId)
            .ToDictionary(group => group.Key, group => group.Select(link => link.PrerequisiteSkillId).ToList());
        graph[skillId] = newPrerequisites.ToList();

        // A cycle exists if skillId can be reached again by following prerequisites from it.
        var stack = new Stack<int>(newPrerequisites);
        var seen = new HashSet<int>();
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (current == skillId)
            {
                return true;
            }

            if (seen.Add(current) && graph.TryGetValue(current, out var next))
            {
                foreach (var id in next)
                {
                    stack.Push(id);
                }
            }
        }

        return false;
    }

    // ------------------------------------------------------------------------------------------
    // Bosses

    public async Task<IReadOnlyList<BossAdminItem>> GetBossesAsync()
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var bosses = await _context.Bosses.AsNoTracking()
            .Include(boss => boss.Category)
            .Include(boss => boss.Skills).ThenInclude(link => link.Skill)
            .OrderBy(boss => boss.DisplayOrder).ThenBy(boss => boss.Name)
            .ToListAsync();
        var battles = await _context.BossBattles.AsNoTracking()
            .GroupBy(battle => battle.BossId)
            .Select(group => new
            {
                group.Key,
                Finished = group.Count(battle => battle.Outcome != BossBattleOutcome.InProgress),
                Victories = group.Count(battle => battle.Outcome == BossBattleOutcome.Victory)
            })
            .ToDictionaryAsync(row => row.Key);
        var questionCounts = await CountQuestionsBySkillAsync();

        return bosses.Select(boss => new BossAdminItem(
            boss.Id,
            boss.Name,
            boss.Illustration,
            boss.Category.DisplayWorldName,
            boss.Skills.Select(link => link.Skill.Name).ToList(),
            boss.MaxHealth,
            boss.HitsToDefeat,
            boss.PlayerHearts,
            boss.RequiredMasteryPercent,
            boss.RequiredPlayerLevel,
            boss.XpReward,
            boss.IsActive,
            battles.TryGetValue(boss.Id, out var stats) ? stats.Finished : 0,
            stats?.Victories ?? 0,
            boss.Skills.Sum(link => questionCounts.GetValueOrDefault((link.Skill.TopicId, link.Skill.LevelId))),
            BossRules.QuestionsNeeded(boss.HitsToDefeat, boss.PlayerHearts))).ToList();
    }

    public async Task<BossEditModel?> GetBossAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);
        var boss = await _context.Bosses.AsNoTracking().Include(item => item.Skills).FirstOrDefaultAsync(item => item.Id == id);
        return boss is null ? null : new BossEditModel
        {
            Id = boss.Id,
            Name = boss.Name,
            Description = boss.Description,
            Illustration = boss.Illustration,
            CategoryId = boss.CategoryId,
            MaxHealth = boss.MaxHealth,
            HitsToDefeat = boss.HitsToDefeat,
            PlayerHearts = boss.PlayerHearts,
            RequiredMasteryPercent = boss.RequiredMasteryPercent,
            RequiredPlayerLevel = boss.RequiredPlayerLevel,
            XpReward = boss.XpReward,
            DisplayOrder = boss.DisplayOrder,
            IsActive = boss.IsActive,
            SkillIds = boss.Skills.Select(link => link.SkillId).ToList()
        };
    }

    public async Task<int> SaveBossAsync(BossEditModel model)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var name = Clean(model.Name, 100, "Give the boss a name.");
        var description = Clean(model.Description, 500, "Describe the boss.");
        if (!AdventureArt.BossArt.Contains(model.Illustration))
        {
            throw new ArgumentException("Choose one of the available boss illustrations.");
        }

        if (model.MaxHealth is < 20 or > 1000 || model.HitsToDefeat is < 3 or > 15 || model.PlayerHearts is < 1 or > 5
            || model.RequiredMasteryPercent is < 0 or > 100 || model.RequiredPlayerLevel is < 1 or > 50 || model.XpReward is < 0 or > 1000)
        {
            throw new ArgumentException("One of the battle values is out of range.");
        }

        if (!await _context.Categories.AnyAsync(category => category.Id == model.CategoryId))
        {
            throw new ArgumentException("Select an existing world.");
        }

        if (await _context.Bosses.AnyAsync(boss => boss.Name == name && boss.Id != model.Id))
        {
            throw new ArgumentException("Another boss already has this name.");
        }

        var skillIds = model.SkillIds.Distinct().ToList();
        if (skillIds.Count == 0)
        {
            throw new ArgumentException("Link at least one skill: the boss's questions come from its skills.");
        }

        var skills = await _context.Skills.AsNoTracking().Where(skill => skillIds.Contains(skill.Id))
            .Select(skill => new { skill.Id, skill.Topic.CategoryId }).ToListAsync();
        if (skills.Count != skillIds.Count)
        {
            throw new ArgumentException("A selected skill no longer exists.");
        }

        if (skills.Any(skill => skill.CategoryId != model.CategoryId))
        {
            throw new ArgumentException("Every skill of the boss must belong to the boss's world.");
        }

        Boss boss;
        if (model.Id == 0)
        {
            boss = new Boss();
            _context.Bosses.Add(boss);
        }
        else
        {
            boss = await _context.Bosses.Include(item => item.Skills).FirstOrDefaultAsync(item => item.Id == model.Id)
                ?? throw new ArgumentException("This boss no longer exists.");
        }

        boss.Name = name;
        boss.Description = description;
        boss.Illustration = model.Illustration;
        boss.CategoryId = model.CategoryId;
        boss.MaxHealth = model.MaxHealth;
        boss.HitsToDefeat = model.HitsToDefeat;
        boss.PlayerHearts = model.PlayerHearts;
        boss.RequiredMasteryPercent = model.RequiredMasteryPercent;
        boss.RequiredPlayerLevel = model.RequiredPlayerLevel;
        boss.XpReward = model.XpReward;
        boss.DisplayOrder = model.DisplayOrder;
        boss.IsActive = model.IsActive;

        boss.Skills.Clear();
        foreach (var skillId in skillIds)
        {
            boss.Skills.Add(new BossSkill { SkillId = skillId });
        }

        await _context.SaveChangesAsync();
        return boss.Id;
    }

    public async Task<DeleteResult> DeleteBossAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var boss = await _context.Bosses.FirstOrDefaultAsync(item => item.Id == id);
        if (boss is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "This boss no longer exists.");
        }

        var accessories = await _context.CompanionAccessories.Where(item => item.BossId == id).Select(item => item.Name).ToListAsync();
        if (accessories.Count > 0)
        {
            return new DeleteResult(DeleteOutcome.Blocked, $"Fox accessories are won by defeating it: {string.Join(", ", accessories)}. Change them first.");
        }

        if (await _context.BossBattles.AnyAsync(battle => battle.BossId == id))
        {
            boss.IsActive = false;
            await _context.SaveChangesAsync();
            return new DeleteResult(DeleteOutcome.Deactivated, "Students have already fought this boss, so it was deactivated to keep their battle history.");
        }

        _context.Bosses.Remove(boss);
        await _context.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, "The boss was deleted.");
    }

    // ------------------------------------------------------------------------------------------
    // Accessories

    public async Task<IReadOnlyList<AccessoryAdminItem>> GetAccessoriesAsync()
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var unlocked = await _context.PlayerRewards.AsNoTracking()
            .Where(reward => reward.Kind == RewardKind.AccessoryUnlocked)
            .GroupBy(reward => reward.ReferenceId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);

        return (await _context.CompanionAccessories.AsNoTracking()
                .Include(item => item.Boss)
                .OrderBy(item => item.Slot).ThenBy(item => item.DisplayOrder)
                .ToListAsync())
            .Select(item => new AccessoryAdminItem(
                item.Id, item.Code, item.Name, item.Description, item.Slot, item.Art, item.UnlockCriteria, item.Threshold,
                item.BossId, item.Boss?.Name, item.DisplayOrder, item.IsActive, unlocked.GetValueOrDefault(item.Id)))
            .ToList();
    }

    public async Task<int> SaveAccessoryAsync(AccessoryEditModel model)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var code = (model.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z0-9_]{2,50}$"))
        {
            throw new ArgumentException("Use 2-50 capital letters, digits or underscores for the code.");
        }

        var name = Clean(model.Name, 100, "Give the accessory a name.");
        var description = Clean(model.Description, 300, "Describe the accessory.");
        if (!AdventureArt.AccessoryArt.Contains(model.Art))
        {
            throw new ArgumentException("Choose one of the available accessory drawings.");
        }

        if (!Enum.IsDefined(model.Slot) || !Enum.IsDefined(model.UnlockCriteria))
        {
            throw new ArgumentException("Choose a slot and an unlock condition.");
        }

        if (model.UnlockCriteria == AccessoryUnlock.SpecificBoss)
        {
            if (model.BossId is not { } bossId || !await _context.Bosses.AnyAsync(boss => boss.Id == bossId))
            {
                throw new ArgumentException("Choose the boss to defeat.");
            }
        }
        else if (model.Threshold < 1)
        {
            throw new ArgumentException("The threshold must be at least 1.");
        }

        if (model.UnlockCriteria == AccessoryUnlock.CompanionStage && model.Threshold is < 1 or > 3)
        {
            throw new ArgumentException("The fox stage must be 1, 2 or 3.");
        }

        if (await _context.CompanionAccessories.AnyAsync(item => item.Code == code && item.Id != model.Id))
        {
            throw new ArgumentException("Another accessory already uses this code.");
        }

        CompanionAccessory accessory;
        if (model.Id == 0)
        {
            accessory = new CompanionAccessory();
            _context.CompanionAccessories.Add(accessory);
        }
        else
        {
            accessory = await _context.CompanionAccessories.FirstOrDefaultAsync(item => item.Id == model.Id)
                ?? throw new ArgumentException("This accessory no longer exists.");
        }

        accessory.Code = code;
        accessory.Name = name;
        accessory.Description = description;
        accessory.Slot = model.Slot;
        accessory.Art = model.Art;
        accessory.UnlockCriteria = model.UnlockCriteria;
        accessory.Threshold = model.UnlockCriteria == AccessoryUnlock.SpecificBoss ? 1 : model.Threshold;
        accessory.BossId = model.UnlockCriteria == AccessoryUnlock.SpecificBoss ? model.BossId : null;
        accessory.DisplayOrder = model.DisplayOrder;
        accessory.IsActive = model.IsActive;

        await _context.SaveChangesAsync();
        return accessory.Id;
    }

    public async Task<DeleteResult> DeleteAccessoryAsync(int id)
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var accessory = await _context.CompanionAccessories.FirstOrDefaultAsync(item => item.Id == id);
        if (accessory is null)
        {
            return new DeleteResult(DeleteOutcome.NotFound, "This accessory no longer exists.");
        }

        if (await _context.PlayerRewards.AnyAsync(reward => reward.Kind == RewardKind.AccessoryUnlocked && reward.ReferenceId == id))
        {
            accessory.IsActive = false;
            await _context.SaveChangesAsync();
            return new DeleteResult(DeleteOutcome.Deactivated, "Students already own this accessory, so it was deactivated (they keep it, no one else can unlock it).");
        }

        _context.CompanionAccessories.Remove(accessory);
        await _context.SaveChangesAsync();
        return new DeleteResult(DeleteOutcome.Deleted, "The accessory was deleted.");
    }

    // ------------------------------------------------------------------------------------------
    // Statistics

    public async Task<AdventureAdminMetrics> GetMetricsAsync()
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var rewardCounts = await _context.PlayerRewards.AsNoTracking()
            .GroupBy(reward => reward.Kind)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);

        var battleRows = await _context.BossBattles.AsNoTracking()
            .Where(battle => battle.Outcome != BossBattleOutcome.InProgress)
            .Select(battle => new { battle.BossId, battle.Boss.Name, battle.PlayerId, battle.Outcome })
            .ToListAsync();
        var battles = battleRows
            .GroupBy(battle => new { battle.BossId, battle.Name })
            .Select(group => new BossStat(
                group.Key.BossId,
                group.Key.Name,
                group.Count(),
                group.Count(battle => battle.Outcome == BossBattleOutcome.Victory),
                group.Select(battle => battle.PlayerId).Distinct().Count()))
            .ToList();

        var stages = await _context.PlayerCompanions.AsNoTracking()
            .GroupBy(companion => companion.Stage)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);

        // Per skill: players who answered its questions, players who mastered it, and their success rate.
        // One row per (skill, player) in SQL; distinct players are counted in memory (portable across providers).
        var perPlayer = await _context.SessionAnswers.AsNoTracking()
            .Where(answer => answer.Question.TopicId != null)
            .GroupBy(answer => new { TopicId = answer.Question.TopicId!.Value, answer.Question.LevelId, answer.GameSession.PlayerId })
            .Select(group => new
            {
                group.Key.TopicId,
                group.Key.LevelId,
                Total = group.Count(),
                Correct = group.Sum(answer => answer.IsCorrect ? 1 : 0)
            })
            .ToListAsync();
        var answers = perPlayer
            .GroupBy(row => new { row.TopicId, row.LevelId })
            .Select(group => new
            {
                group.Key.TopicId,
                group.Key.LevelId,
                Players = group.Count(),
                Total = group.Sum(row => row.Total),
                Correct = group.Sum(row => row.Correct)
            })
            .ToList();
        var skills = await _context.Skills.AsNoTracking()
            .Select(skill => new { skill.Id, skill.Name, skill.TopicId, skill.LevelId, Zone = skill.Topic.ZoneName != "" ? skill.Topic.ZoneName : skill.Topic.Name })
            .ToListAsync();
        var masteredBySkill = await _context.PlayerRewards.AsNoTracking()
            .Where(reward => reward.Kind == RewardKind.SkillMastered)
            .GroupBy(reward => reward.ReferenceId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count);

        var skillStats = skills
            .Select(skill => new { skill, stats = answers.FirstOrDefault(row => row.TopicId == skill.TopicId && row.LevelId == skill.LevelId) })
            .Where(row => row.stats is not null)
            .Select(row => new SkillStat(
                row.skill.Id, row.skill.Name, row.skill.Zone, row.stats!.Players,
                masteredBySkill.GetValueOrDefault(row.skill.Id),
                AdaptiveRules.Percent(row.stats.Correct, row.stats.Total)))
            .OrderByDescending(stat => stat.Players).ThenBy(stat => stat.AverageMastery)
            .Take(12)
            .ToList();

        return new AdventureAdminMetrics
        {
            Skills = skills.Count,
            Bosses = await _context.Bosses.CountAsync(boss => boss.IsActive),
            Zones = await _context.Topics.CountAsync(topic => topic.IsActive),
            SkillsMasteredTotal = rewardCounts.GetValueOrDefault(RewardKind.SkillMastered),
            ZonesUnlockedTotal = rewardCounts.GetValueOrDefault(RewardKind.ZoneUnlocked),
            BossBattles = battles.Sum(stat => stat.Battles),
            BossVictories = battles.Sum(stat => stat.Victories),
            CompanionStages = stages,
            BossStats = battles.OrderByDescending(stat => stat.Battles).ToList(),
            SkillStats = skillStats
        };
    }

    // ------------------------------------------------------------------------------------------

    private async Task<Dictionary<(int TopicId, int LevelId), int>> CountQuestionsBySkillAsync() =>
        (await _context.Questions.AsNoTracking()
            .Where(question => question.IsActive && question.TopicId != null)
            .GroupBy(question => new { question.TopicId, question.LevelId })
            .Select(group => new { group.Key.TopicId, group.Key.LevelId, Count = group.Count() })
            .ToListAsync())
        .ToDictionary(row => (row.TopicId!.Value, row.LevelId), row => row.Count);

    private static string Clean(string? value, int maxLength, string requiredMessage)
    {
        var text = (value ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            throw new ArgumentException(requiredMessage);
        }

        if (text.Length > maxLength)
        {
            throw new ArgumentException($"This text is limited to {maxLength} characters.");
        }

        return text;
    }
}
