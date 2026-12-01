using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>
/// The unified progression system. One snapshot is computed from the player's persisted answers
/// (games, boss battles and revisions), completed missions, boss battles and reward log, then the
/// rules of <see cref="SkillMasteryRules"/>, <see cref="ZoneRules"/>, <see cref="StarRules"/> and
/// <see cref="CompanionRules"/> are applied. Nothing is trusted from the client.
/// </summary>
public class ProgressionService : IProgressionService
{
    private readonly EduQuestDbContext _context;
    private readonly ProgressionSettings _settings;
    private readonly LearningSettings _learning;

    public ProgressionService(EduQuestDbContext context, ProgressionSettings settings, LearningSettings learning)
    {
        _context = context;
        _settings = settings;
        _learning = learning;
    }

    public async Task<AdventureSnapshot> GetSnapshotAsync(string playerId) => (await ComputeAsync(playerId)).Snapshot;

    public async Task<string?> GetMissionLockReasonAsync(string playerId, int topicId, int levelId)
    {
        var snapshot = await GetSnapshotAsync(playerId);
        var zone = snapshot.Zone(topicId);
        if (zone is null)
        {
            return "This zone is not available.";
        }

        if (!zone.Unlocked)
        {
            return $"{zone.ZoneName} is still locked. {string.Join(" ", zone.UnlockConditions)}".Trim();
        }

        var skill = snapshot.Skill(topicId, levelId);
        if (skill is { Unlocked: false })
        {
            return $"The mission \"{skill.Name}\" is still locked. Master {JoinNames(skill.MissingPrerequisites)} first.";
        }

        return null;
    }

    public async Task<IReadOnlyCollection<int>> GetPlayableTopicIdsAsync(string playerId, int categoryId, int levelId)
    {
        var snapshot = await GetSnapshotAsync(playerId);
        var world = snapshot.World(categoryId);
        if (world is null)
        {
            return Array.Empty<int>();
        }

        return world.Zones
            .Where(zone => zone.Unlocked && snapshot.Skill(zone.TopicId, levelId) is not { Unlocked: false })
            .Select(zone => zone.TopicId)
            .ToList();
    }

    public async Task<IReadOnlyList<RewardEventView>> GetRecentRewardsAsync(string playerId, int take = 8)
    {
        take = Math.Clamp(take, 1, 50);
        var rewards = await _context.PlayerRewards.AsNoTracking()
            .Where(item => item.PlayerId == playerId)
            .OrderByDescending(item => item.CreatedAt)
            .Take(take)
            .ToListAsync();

        var badges = await _context.UserBadges.AsNoTracking()
            .Where(item => item.PlayerId == playerId)
            .OrderByDescending(item => item.EarnedAt)
            .Take(take)
            .Select(item => new { item.Badge.Name, item.Badge.Icon, item.EarnedAt })
            .ToListAsync();

        return rewards
            .Select(item => new RewardEventView(item.Kind, item.Title, RewardIcon(item.Kind), item.CreatedAt, RewardUrl(item.Kind)))
            .Concat(badges.Select(badge => new RewardEventView(0, $"Badge earned: {badge.Name}", badge.Icon, badge.EarnedAt, "/student/achievements")))
            .OrderByDescending(item => item.When)
            .Take(take)
            .ToList();
    }

    public async Task<IReadOnlyList<SkillChange>> GetSkillChangesAsync(string playerId, int sessionId)
    {
        var owned = await _context.GameSessions.AsNoTracking().AnyAsync(session => session.Id == sessionId && session.PlayerId == playerId);
        if (!owned)
        {
            return Array.Empty<SkillChange>();
        }

        var computation = await ComputeAsync(playerId);
        var touched = computation.Attempts
            .Where(attempt => attempt.SessionId == sessionId)
            .Select(attempt => (attempt.TopicId, attempt.LevelId))
            .Distinct()
            .ToList();

        var changes = new List<SkillChange>();
        foreach (var (topicId, levelId) in touched)
        {
            if (computation.Snapshot.Skill(topicId, levelId) is not { } skill)
            {
                continue;
            }

            var before = SkillMasteryRules.Compute(
                computation.Attempts
                    .Where(attempt => attempt.TopicId == topicId && attempt.LevelId == levelId && attempt.SessionId != sessionId)
                    .Select(attempt => attempt.Attempt),
                skill.QuestionsAvailable,
                _settings);
            changes.Add(new SkillChange(skill, before.Percent));
        }

        return changes.OrderByDescending(change => change.Delta).ToList();
    }

    public async Task ApplyLearningRewardsAsync(string playerId, RewardSummary summary)
    {
        var computation = await ComputeAsync(playerId);
        await RecordLearningAsync(playerId, computation, summary);
    }

    public async Task ApplyCompanionRewardsAsync(string playerId, RewardSummary summary)
    {
        var computation = await ComputeAsync(playerId);

        // The player level may have changed since the learning rewards: zones gated by level can open now.
        await RecordLearningAsync(playerId, computation, summary);
        var snapshot = computation.Snapshot;

        var companion = await _context.PlayerCompanions.FirstOrDefaultAsync(item => item.PlayerId == playerId);
        if (companion is null)
        {
            companion = new PlayerCompanion { PlayerId = playerId, CreatedAt = DateTime.UtcNow };
            _context.PlayerCompanions.Add(companion);
            if (!await RewardLedger.TrySaveAsync<PlayerCompanion>(_context))
            {
                companion = await _context.PlayerCompanions.FirstAsync(item => item.PlayerId == playerId);
            }
        }

        var metrics = BuildMetrics(snapshot, companion.Stage);
        var stage = CompanionRules.StageFor(metrics, _settings);
        if (stage > companion.Stage)
        {
            companion.Stage = stage;
            companion.EvolvedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            if (await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.CompanionEvolved, (int)stage,
                    $"{companion.Name} evolved into a {CompanionRules.Info(stage).Name}"))
            {
                summary.EvolvedTo = stage;
            }
            metrics = metrics with { Stage = stage };
        }

        var owned = (await _context.PlayerRewards.AsNoTracking()
                .Where(item => item.PlayerId == playerId && item.Kind == RewardKind.AccessoryUnlocked)
                .Select(item => item.ReferenceId)
                .ToListAsync())
            .ToHashSet();

        var accessories = await _context.CompanionAccessories.AsNoTracking()
            .Where(item => item.IsActive)
            .OrderBy(item => item.DisplayOrder)
            .ToListAsync();

        foreach (var accessory in accessories.Where(item => !owned.Contains(item.Id) && CompanionRules.IsAccessoryEarned(item, metrics)))
        {
            if (!await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.AccessoryUnlocked, accessory.Id, $"New fox accessory: {accessory.Name}"))
            {
                continue;
            }

            // A new item is put on straight away if that slot is free.
            var equipped = false;
            switch (accessory.Slot)
            {
                case AccessorySlot.Hat when companion.HatId is null: companion.HatId = accessory.Id; equipped = true; break;
                case AccessorySlot.Scarf when companion.ScarfId is null: companion.ScarfId = accessory.Id; equipped = true; break;
                case AccessorySlot.Effect when companion.EffectId is null: companion.EffectId = accessory.Id; equipped = true; break;
                case AccessorySlot.Fur when companion.FurId is null: companion.FurId = accessory.Id; equipped = true; break;
            }

            summary.NewAccessories.Add(new AccessoryView
            {
                Id = accessory.Id,
                Code = accessory.Code,
                Name = accessory.Name,
                Description = accessory.Description,
                Slot = accessory.Slot,
                Art = accessory.Art,
                Unlocked = true,
                Equipped = equipped
            });
        }

        await _context.SaveChangesAsync();
    }

    // ------------------------------------------------------------------------------------------
    // Rewards

    private async Task RecordLearningAsync(string playerId, Computation computation, RewardSummary summary)
    {
        var snapshot = computation.Snapshot;

        foreach (var skill in snapshot.Skills.Where(skill => skill.Mastered && !computation.RecordedMastery.Contains(skill.Id)))
        {
            if (await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.SkillMastered, skill.Id, $"Mastered the skill {skill.Name}"))
            {
                computation.RecordedMastery.Add(skill.Id);
                summary.MasteredSkills.Add(skill.Name);
                await RewardLedger.AddXpAsync(_context, playerId, $"skill:{skill.Id}", _settings.SkillMasteredXp, $"Skill mastered: {skill.Name}", summary);
            }
        }

        foreach (var zone in snapshot.Zones)
        {
            if (zone.Unlocked && RequiredUnlocking(zone)
                && await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.ZoneUnlocked, zone.TopicId, $"Unlocked {zone.ZoneName}"))
            {
                summary.UnlockedZones.Add(zone.ZoneName);
            }

            if (zone.Status >= ZoneStatus.Completed && zone.Skills.Count > 0
                && await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.ZoneCompleted, zone.TopicId, $"Completed {zone.ZoneName}"))
            {
                summary.CompletedZones.Add(zone.ZoneName);
                await RewardLedger.AddXpAsync(_context, playerId, $"zone-complete:{zone.TopicId}", _settings.ZoneCompletedXp, $"Zone completed: {zone.ZoneName}", summary);
            }

            if (zone.Status == ZoneStatus.Mastered && zone.Skills.Count > 0
                && await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.ZoneMastered, zone.TopicId, $"Mastered {zone.ZoneName}"))
            {
                await RewardLedger.AddXpAsync(_context, playerId, $"zone-master:{zone.TopicId}", _settings.ZoneMasteredXp, $"Zone mastered: {zone.ZoneName}", summary);
            }
        }
    }

    /// <summary>Zones open from the start are not announced as "unlocked".</summary>
    private static bool RequiredUnlocking(ZoneView zone)
    {
        if (zone.RequiredPlayerLevel > 1)
        {
            return true;
        }

        if (zone.Skills.Count == 0)
        {
            return false;
        }

        var entryLevel = zone.Skills.Min(skill => skill.LevelNumber);
        return zone.Skills.Where(skill => skill.LevelNumber == entryLevel).All(skill => skill.PrerequisiteIds.Count > 0);
    }

    private static ProgressMetrics BuildMetrics(AdventureSnapshot snapshot, CompanionStage stage) =>
        CompanionRules.Metrics(snapshot, stage);

    // ------------------------------------------------------------------------------------------
    // Snapshot computation

    private sealed record AttemptRow(int? SessionId, int TopicId, int LevelId, SkillAttempt Attempt);

    private sealed class Computation
    {
        public AdventureSnapshot Snapshot { get; init; } = new();
        public List<AttemptRow> Attempts { get; init; } = new();
        public HashSet<int> RecordedMastery { get; init; } = new();
    }

    private async Task<Computation> ComputeAsync(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("A signed-in student is required.");
        }

        // Content
        var categories = await _context.Categories.AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.DisplayOrder).ThenBy(category => category.Name)
            .ToListAsync();
        var topics = await _context.Topics.AsNoTracking()
            .Where(topic => topic.IsActive && topic.Category.IsActive)
            .OrderBy(topic => topic.DisplayOrder).ThenBy(topic => topic.Name)
            .ToListAsync();
        var levels = await _context.Levels.AsNoTracking().ToDictionaryAsync(level => level.Id);
        var skills = await _context.Skills.AsNoTracking()
            .Where(skill => skill.IsActive && skill.Topic.IsActive)
            .ToListAsync();
        var skillIds = skills.Select(skill => skill.Id).ToHashSet();
        var prerequisites = (await _context.SkillPrerequisites.AsNoTracking()
                .Select(link => new { link.SkillId, link.PrerequisiteSkillId })
                .ToListAsync())
            .Where(link => skillIds.Contains(link.SkillId) && skillIds.Contains(link.PrerequisiteSkillId))
            .GroupBy(link => link.SkillId)
            .ToDictionary(group => group.Key, group => group.Select(link => link.PrerequisiteSkillId).ToList());
        var questionCounts = (await _context.Questions.AsNoTracking()
                .Where(question => question.IsActive && question.TopicId != null)
                .GroupBy(question => new { question.TopicId, question.LevelId })
                .Select(group => new { group.Key.TopicId, group.Key.LevelId, Count = group.Count() })
                .ToListAsync())
            .ToDictionary(row => (row.TopicId!.Value, row.LevelId), row => row.Count);
        var bosses = await _context.Bosses.AsNoTracking()
            .Include(boss => boss.Skills)
            .Where(boss => boss.IsActive && boss.Category.IsActive)
            .OrderBy(boss => boss.DisplayOrder).ThenBy(boss => boss.Name)
            .ToListAsync();

        // Player activity
        var gameAttempts = await _context.SessionAnswers.AsNoTracking()
            .Where(answer => answer.GameSession.PlayerId == playerId && answer.Question.TopicId != null)
            .Select(answer => new { answer.GameSessionId, answer.QuestionId, TopicId = answer.Question.TopicId!.Value, answer.Question.LevelId, answer.IsCorrect, answer.AnsweredAt })
            .ToListAsync();
        var revisionAttempts = await _context.RevisionAttempts.AsNoTracking()
            .Where(attempt => attempt.PlayerId == playerId && attempt.Question.TopicId != null)
            .Select(attempt => new { attempt.QuestionId, TopicId = attempt.Question.TopicId!.Value, attempt.Question.LevelId, attempt.IsCorrect, attempt.AttemptedAt })
            .ToListAsync();
        var recordedMastery = (await _context.PlayerRewards.AsNoTracking()
                .Where(reward => reward.PlayerId == playerId && reward.Kind == RewardKind.SkillMastered)
                .Select(reward => new { reward.ReferenceId, reward.CreatedAt })
                .ToListAsync())
            .ToDictionary(row => row.ReferenceId, row => row.CreatedAt);
        var missions = await _context.GameSessions.AsNoTracking()
            .Where(session => session.PlayerId == playerId && session.Mode == GameMode.Mission && session.CompletedAt != null)
            .Select(session => new { session.TopicId, session.LevelId, session.CorrectAnswers, session.TotalQuestions })
            .ToListAsync();
        var battles = await _context.BossBattles.AsNoTracking()
            .Where(battle => battle.PlayerId == playerId)
            .Select(battle => new { battle.Id, battle.BossId, battle.Outcome, battle.Stars, battle.StartedAt })
            .ToListAsync();
        var progress = await _context.PlayerProgresses.AsNoTracking().FirstOrDefaultAsync(item => item.PlayerId == playerId);

        var xp = progress?.XpPoints ?? 0;
        var playerLevel = XpRules.LevelForXp(xp);

        var attempts = gameAttempts
            .Select(row => new AttemptRow(row.GameSessionId, row.TopicId, row.LevelId, new SkillAttempt(row.QuestionId, row.IsCorrect, row.AnsweredAt)))
            .Concat(revisionAttempts.Select(row => new AttemptRow(null, row.TopicId, row.LevelId, new SkillAttempt(row.QuestionId, row.IsCorrect, row.AttemptedAt))))
            .ToList();
        var attemptsBySkill = attempts
            .GroupBy(row => (row.TopicId, row.LevelId))
            .ToDictionary(group => group.Key, group => group.Select(row => row.Attempt).ToList());

        var bestMissionPercent = missions
            .Where(mission => mission.TopicId.HasValue && mission.TotalQuestions > 0)
            .GroupBy(mission => (mission.TopicId!.Value, mission.LevelId))
            .ToDictionary(group => group.Key, group => group.Max(mission => AdaptiveRules.Percent(mission.CorrectAnswers, mission.TotalQuestions)));

        var topicById = topics.ToDictionary(topic => topic.Id);
        var skillById = skills.Where(skill => topicById.ContainsKey(skill.TopicId)).ToDictionary(skill => skill.Id);

        // Mastery of every skill, then unlocks in dependency order (cycles are treated as locked).
        var mastery = skillById.Values.ToDictionary(
            skill => skill.Id,
            skill => SkillMasteryRules.Compute(
                attemptsBySkill.GetValueOrDefault((skill.TopicId, skill.LevelId)) ?? new List<SkillAttempt>(),
                questionCounts.GetValueOrDefault((skill.TopicId, skill.LevelId)),
                _settings));

        var unlocked = new Dictionary<int, bool>();
        var mastered = new Dictionary<int, bool>();
        var visiting = new HashSet<int>();

        bool IsMastered(int skillId)
        {
            if (mastered.TryGetValue(skillId, out var known))
            {
                return known;
            }

            var skill = skillById[skillId];
            var result = IsUnlocked(skillId)
                         && (recordedMastery.ContainsKey(skillId) || SkillMasteryRules.ReachesMastery(mastery[skillId], skill.MasteryThreshold));
            mastered[skillId] = result;
            return result;
        }

        bool IsUnlocked(int skillId)
        {
            if (unlocked.TryGetValue(skillId, out var known))
            {
                return known;
            }

            if (!visiting.Add(skillId))
            {
                return false; // Cycle.
            }

            var skill = skillById[skillId];
            var levelReached = playerLevel >= topicById[skill.TopicId].RequiredPlayerLevel;
            var result = levelReached && prerequisites.GetValueOrDefault(skillId, new List<int>())
                .Where(skillById.ContainsKey)
                .All(IsMastered);
            visiting.Remove(skillId);
            unlocked[skillId] = result;
            return result;
        }

        SkillView BuildSkill(Skill skill)
        {
            var topic = topicById[skill.TopicId];
            var level = levels.GetValueOrDefault(skill.LevelId);
            var prereqIds = prerequisites.GetValueOrDefault(skill.Id, new List<int>()).Where(skillById.ContainsKey).ToList();
            var isUnlocked = IsUnlocked(skill.Id);
            var isMastered = IsMastered(skill.Id);
            return new SkillView
            {
                Id = skill.Id,
                Name = skill.Name,
                Description = skill.Description,
                CategoryId = topic.CategoryId,
                TopicId = topic.Id,
                TopicName = topic.Name,
                ZoneName = topic.DisplayZoneName,
                LevelId = skill.LevelId,
                LevelNumber = level?.LevelNumber ?? 1,
                LevelName = level?.Name ?? string.Empty,
                MasteryThreshold = skill.MasteryThreshold,
                Mastery = mastery[skill.Id],
                Status = SkillMasteryRules.Status(isUnlocked, isMastered, mastery[skill.Id], _settings),
                QuestionsAvailable = questionCounts.GetValueOrDefault((skill.TopicId, skill.LevelId)),
                Stars = bestMissionPercent.TryGetValue((skill.TopicId, skill.LevelId), out var best) ? StarRules.ForPercent(best, _learning) : 0,
                PrerequisiteIds = prereqIds,
                MissingPrerequisites = prereqIds.Where(id => !IsMastered(id)).Select(id => skillById[id].Name).ToList(),
                MasteredAt = recordedMastery.TryGetValue(skill.Id, out var at) ? at : null,
                LastPracticedAt = attemptsBySkill.TryGetValue((skill.TopicId, skill.LevelId), out var list) && list.Count > 0
                    ? list.Max(attempt => attempt.AnsweredAt)
                    : null
            };
        }

        var skillViews = skillById.Values
            .OrderBy(skill => levels.GetValueOrDefault(skill.LevelId)?.LevelNumber ?? 0)
            .Select(BuildSkill)
            .ToList();

        ZoneView BuildZone(Topic topic)
        {
            var zoneSkills = skillViews.Where(skill => skill.TopicId == topic.Id).OrderBy(skill => skill.LevelNumber).ToList();
            var levelReached = playerLevel >= topic.RequiredPlayerLevel;
            var hasAttempts = attempts.Any(row => row.TopicId == topic.Id);
            var status = ZoneRules.Status(zoneSkills.Select(skill => skill.Status).ToList(), levelReached, hasAttempts);

            var conditions = new List<string>();
            if (status == ZoneStatus.Locked)
            {
                if (!levelReached)
                {
                    conditions.Add($"Reach player level {topic.RequiredPlayerLevel}.");
                }

                if (zoneSkills.Count > 0)
                {
                    var entryLevel = zoneSkills.Min(skill => skill.LevelNumber);
                    var missing = zoneSkills
                        .Where(skill => skill.LevelNumber == entryLevel)
                        .SelectMany(skill => skill.PrerequisiteIds)
                        .Distinct()
                        .Where(id => !IsMastered(id))
                        .Select(id => $"{skillById[id].Name} ({topicById[skillById[id].TopicId].DisplayZoneName})")
                        .ToList();
                    if (missing.Count > 0)
                    {
                        conditions.Add($"Master {JoinNames(missing)}.");
                    }
                }
            }

            return new ZoneView
            {
                TopicId = topic.Id,
                CategoryId = topic.CategoryId,
                TopicName = topic.Name,
                ZoneName = topic.DisplayZoneName,
                Description = topic.Description,
                Landmark = topic.Landmark,
                DisplayOrder = topic.DisplayOrder,
                RequiredPlayerLevel = topic.RequiredPlayerLevel,
                Status = status,
                MasteryPercent = zoneSkills.Count == 0 ? 0 : (int)Math.Round(zoneSkills.Average(skill => skill.MasteryPercent)),
                Stars = zoneSkills.Sum(skill => skill.Stars),
                MaxStars = zoneSkills.Count * StarRules.MaxStarsPerMission,
                Skills = zoneSkills,
                UnlockConditions = conditions
            };
        }

        var zoneViews = topics.Select(BuildZone).ToList();
        var skillViewById = skillViews.ToDictionary(skill => skill.Id);

        BossView BuildBoss(Boss boss, Category category)
        {
            var linked = boss.Skills.Select(link => link.SkillId).Where(skillViewById.ContainsKey).Select(id => skillViewById[id]).ToList();
            var requirements = linked
                .Select(skill => new BossSkillRequirement(
                    skill.Id, skill.Name, skill.ZoneName, skill.MasteryPercent, skill.Unlocked,
                    skill.Unlocked && (skill.Mastered || skill.MasteryPercent >= boss.RequiredMasteryPercent)))
                .ToList();
            var unmet = new List<string>();
            if (linked.Count == 0)
            {
                unmet.Add("This boss has no active skills yet.");
            }
            if (playerLevel < boss.RequiredPlayerLevel)
            {
                unmet.Add($"Reach player level {boss.RequiredPlayerLevel}.");
            }
            foreach (var requirement in requirements.Where(item => !item.Met))
            {
                unmet.Add(requirement.Unlocked
                    ? $"Reach {boss.RequiredMasteryPercent}% mastery in {requirement.SkillName} (now {requirement.MasteryPercent}%)."
                    : $"Unlock {requirement.SkillName} in {requirement.ZoneName}.");
            }

            var fights = battles.Where(battle => battle.BossId == boss.Id).ToList();
            return new BossView
            {
                Id = boss.Id,
                Name = boss.Name,
                Description = boss.Description,
                Illustration = boss.Illustration,
                CategoryId = boss.CategoryId,
                WorldName = category.DisplayWorldName,
                Color = category.Color,
                MaxHealth = boss.MaxHealth,
                HitsToDefeat = boss.HitsToDefeat,
                PlayerHearts = boss.PlayerHearts,
                XpReward = boss.XpReward,
                Difficulty = linked.Count == 0 ? 1 : Math.Clamp(linked.Max(skill => skill.LevelNumber), 1, 3),
                RequiredPlayerLevel = boss.RequiredPlayerLevel,
                RequiredMasteryPercent = boss.RequiredMasteryPercent,
                Skills = requirements,
                Unlocked = unmet.Count == 0,
                UnmetConditions = unmet,
                Defeated = fights.Any(battle => battle.Outcome == BossBattleOutcome.Victory),
                Victories = fights.Count(battle => battle.Outcome == BossBattleOutcome.Victory),
                Battles = fights.Count(battle => battle.Outcome != BossBattleOutcome.InProgress),
                BestStars = fights.Select(battle => battle.Stars).DefaultIfEmpty(0).Max(),
                ActiveBattleId = fights.Where(battle => battle.Outcome == BossBattleOutcome.InProgress)
                    .OrderByDescending(battle => battle.StartedAt).Select(battle => (int?)battle.Id).FirstOrDefault()
            };
        }

        var worlds = categories.Select(category => new WorldView
        {
            CategoryId = category.Id,
            Name = category.Name,
            WorldName = category.DisplayWorldName,
            Description = category.Description,
            Icon = category.Icon,
            Theme = category.Theme,
            Color = category.Color,
            DisplayOrder = category.DisplayOrder,
            Zones = zoneViews.Where(zone => zone.CategoryId == category.Id).ToList(),
            Bosses = bosses.Where(boss => boss.CategoryId == category.Id).Select(boss => BuildBoss(boss, category)).ToList()
        }).ToList();

        return new Computation
        {
            Snapshot = new AdventureSnapshot
            {
                Xp = xp,
                PlayerLevel = playerLevel,
                MissionsCompleted = missions.Count,
                LongestStreak = progress?.LongestStreak ?? 0,
                Worlds = worlds
            },
            Attempts = attempts,
            RecordedMastery = recordedMastery.Keys.ToHashSet()
        };
    }

    private static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "the previous skills",
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1]
    };

    private static string RewardIcon(RewardKind kind) => kind switch
    {
        RewardKind.SkillMastered => "🌟",
        RewardKind.ZoneUnlocked => "🗝️",
        RewardKind.ZoneCompleted => "🏁",
        RewardKind.ZoneMastered => "👑",
        RewardKind.BossDefeated => "⚔️",
        RewardKind.AccessoryUnlocked => "🎁",
        RewardKind.CompanionEvolved => "✨",
        _ => "🏅"
    };

    private static string RewardUrl(RewardKind kind) => kind switch
    {
        RewardKind.SkillMastered => "/student/skills",
        RewardKind.ZoneUnlocked or RewardKind.ZoneCompleted or RewardKind.ZoneMastered => "/student/worlds",
        RewardKind.BossDefeated => "/student/bosses",
        _ => "/student/companion"
    };
}
