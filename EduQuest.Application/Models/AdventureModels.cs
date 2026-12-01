using EduQuest.Application.Rules;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Models;

public sealed class SkillView
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public int TopicId { get; init; }
    public string TopicName { get; init; } = string.Empty;
    public string ZoneName { get; init; } = string.Empty;
    public int LevelId { get; init; }
    public int LevelNumber { get; init; }
    public string LevelName { get; init; } = string.Empty;
    public int MasteryThreshold { get; init; }
    public MasteryResult Mastery { get; init; } = MasteryResult.Empty;
    public int MasteryPercent => Mastery.Percent;
    public SkillStatus Status { get; init; }
    public bool Unlocked => Status != SkillStatus.Locked;
    public bool Mastered => Status == SkillStatus.Mastered;
    public int QuestionsAvailable { get; init; }
    /// <summary>Best stars earned in this skill's mission (0-3).</summary>
    public int Stars { get; init; }
    public IReadOnlyList<int> PrerequisiteIds { get; init; } = Array.Empty<int>();
    /// <summary>Prerequisites still to master, by name.</summary>
    public IReadOnlyList<string> MissingPrerequisites { get; init; } = Array.Empty<string>();
    public DateTime? MasteredAt { get; init; }
    public DateTime? LastPracticedAt { get; init; }

    public string MissionUrl => $"/game/{CategoryId}/{LevelId}?topic={TopicId}";
}

public sealed class ZoneView
{
    public int TopicId { get; init; }
    public int CategoryId { get; init; }
    public string TopicName { get; init; } = string.Empty;
    public string ZoneName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Landmark { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
    public int RequiredPlayerLevel { get; init; }
    public ZoneStatus Status { get; init; }
    public bool Unlocked => Status != ZoneStatus.Locked;
    public int MasteryPercent { get; init; }
    public int Stars { get; init; }
    public int MaxStars { get; init; }
    public IReadOnlyList<SkillView> Skills { get; init; } = Array.Empty<SkillView>();
    /// <summary>What the player still has to do to unlock the zone.</summary>
    public IReadOnlyList<string> UnlockConditions { get; init; } = Array.Empty<string>();
}

public sealed record BossSkillRequirement(int SkillId, string SkillName, string ZoneName, int MasteryPercent, bool Unlocked, bool Met);

public sealed class BossView
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Illustration { get; init; } = string.Empty;
    public int CategoryId { get; init; }
    public string WorldName { get; init; } = string.Empty;
    public string Color { get; init; } = string.Empty;
    public int MaxHealth { get; init; }
    public int HitsToDefeat { get; init; }
    public int PlayerHearts { get; init; }
    public int XpReward { get; init; }
    /// <summary>1-3: the highest difficulty level among the boss's skills.</summary>
    public int Difficulty { get; init; }
    public int RequiredPlayerLevel { get; init; }
    public int RequiredMasteryPercent { get; init; }
    public IReadOnlyList<BossSkillRequirement> Skills { get; init; } = Array.Empty<BossSkillRequirement>();
    public bool Unlocked { get; init; }
    public IReadOnlyList<string> UnmetConditions { get; init; } = Array.Empty<string>();
    public bool Defeated { get; init; }
    public int BestStars { get; init; }
    public int Victories { get; init; }
    public int Battles { get; init; }
    public int? ActiveBattleId { get; init; }
}

public sealed class WorldView
{
    public int CategoryId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string WorldName { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string Theme { get; init; } = string.Empty;
    public string Color { get; init; } = string.Empty;
    public int DisplayOrder { get; init; }
    public IReadOnlyList<ZoneView> Zones { get; init; } = Array.Empty<ZoneView>();
    public IReadOnlyList<BossView> Bosses { get; init; } = Array.Empty<BossView>();

    public IEnumerable<SkillView> Skills => Zones.SelectMany(zone => zone.Skills);
    public int Stars => Zones.Sum(zone => zone.Stars) + Bosses.Sum(boss => boss.BestStars);
    public int MaxStars => Zones.Sum(zone => zone.MaxStars) + Bosses.Count * StarRules.MaxStarsPerMission;
    public int ZonesUnlocked => Zones.Count(zone => zone.Unlocked);
    public int ZonesCompleted => Zones.Count(zone => zone.Status >= ZoneStatus.Completed);
    public int SkillsMastered => Skills.Count(skill => skill.Mastered);
    public int SkillCount => Skills.Count();
    public int MasteryPercent => SkillCount == 0 ? 0 : (int)Math.Round(Skills.Average(skill => skill.MasteryPercent));
}

/// <summary>The whole adventure state of one player, computed server-side from their real activity.</summary>
public sealed class AdventureSnapshot
{
    public int Xp { get; init; }
    public int PlayerLevel { get; init; } = 1;
    public int MissionsCompleted { get; init; }
    public int LongestStreak { get; init; }
    public IReadOnlyList<WorldView> Worlds { get; init; } = Array.Empty<WorldView>();

    public IEnumerable<ZoneView> Zones => Worlds.SelectMany(world => world.Zones);
    public IEnumerable<SkillView> Skills => Zones.SelectMany(zone => zone.Skills);
    public IEnumerable<BossView> Bosses => Worlds.SelectMany(world => world.Bosses);
    public int TotalStars => Worlds.Sum(world => world.Stars);
    public int SkillsMastered => Skills.Count(skill => skill.Mastered);
    public int ZonesCompleted => Zones.Count(zone => zone.Status >= ZoneStatus.Completed);
    public int BossesDefeated => Bosses.Count(boss => boss.Defeated);

    public WorldView? World(int categoryId) => Worlds.FirstOrDefault(world => world.CategoryId == categoryId);
    public ZoneView? Zone(int topicId) => Zones.FirstOrDefault(zone => zone.TopicId == topicId);
    public SkillView? Skill(int skillId) => Skills.FirstOrDefault(skill => skill.Id == skillId);
    public SkillView? Skill(int topicId, int levelId) => Skills.FirstOrDefault(skill => skill.TopicId == topicId && skill.LevelId == levelId);
    public BossView? Boss(int bossId) => Bosses.FirstOrDefault(boss => boss.Id == bossId);
}

/// <summary>How a skill's mastery moved because of one game or battle.</summary>
public sealed record SkillChange(SkillView Skill, int MasteryBefore)
{
    public int Delta => Skill.MasteryPercent - MasteryBefore;
}

/// <summary>A "learned / unlocked / won" event shown in the latest rewards.</summary>
public sealed record RewardEventView(RewardKind Kind, string Title, string Icon, DateTime When, string? Url);

// ------------------------------------------------------------------------------------------------
// Companion

public sealed class AccessoryView
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public AccessorySlot Slot { get; init; }
    public string Art { get; init; } = string.Empty;
    public bool Unlocked { get; init; }
    public bool Equipped { get; init; }
    public string UnlockHint { get; init; } = string.Empty;
    public int Progress { get; init; }
    public int Target { get; init; }
}

public sealed class CompanionView
{
    public string Name { get; init; } = "Pip";
    public CompanionStage Stage { get; init; } = CompanionStage.LittleExplorer;
    public StageInfo StageInfo { get; init; } = CompanionRules.Info(CompanionStage.LittleExplorer);
    public StageInfo? NextStage { get; init; }
    public IReadOnlyList<RequirementProgress> NextStageRequirements { get; init; } = Array.Empty<RequirementProgress>();
    public DateTime? EvolvedAt { get; init; }
    public IReadOnlyList<AccessoryView> Accessories { get; init; } = Array.Empty<AccessoryView>();

    public string? HatArt => Equipped(AccessorySlot.Hat);
    public string? ScarfArt => Equipped(AccessorySlot.Scarf);
    public string? EffectArt => Equipped(AccessorySlot.Effect);
    public string? FurArt => Equipped(AccessorySlot.Fur);

    private string? Equipped(AccessorySlot slot) => Accessories.FirstOrDefault(item => item.Slot == slot && item.Equipped)?.Art;
}

// ------------------------------------------------------------------------------------------------
// Boss battles

public sealed record StartBossResult(int? BattleId, bool Resumed, string? ErrorMessage)
{
    public static StartBossResult Failed(string message) => new(null, false, message);
}

public sealed class BossBattleState
{
    public int BattleId { get; init; }
    public int SessionId { get; init; }
    public BossView Boss { get; init; } = new();
    public BossFightState Fight { get; init; } = null!;
    public IReadOnlyList<GameQuestionView> Questions { get; init; } = Array.Empty<GameQuestionView>();
    public IReadOnlyDictionary<int, AnswerFeedback> Answers { get; init; } = new Dictionary<int, AnswerFeedback>();
    public int Stars { get; init; }
    public DateTime StartedAt { get; init; }
    public DateTime? CompletedAt { get; init; }

    /// <summary>The next question to answer, or null when the fight is over.</summary>
    public GameQuestionView? CurrentQuestion =>
        Fight.IsOver ? null : Questions.FirstOrDefault(question => !Answers.ContainsKey(question.QuestionId));
}

public sealed record BossAnswerResult(AnswerFeedback Feedback, BossTurn? Turn, BossFightState Fight, RewardSummary? Rewards);
