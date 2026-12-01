using System.ComponentModel.DataAnnotations;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Models;

public sealed record SkillAdminItem(
    int Id,
    string Name,
    string Description,
    int CategoryId,
    string WorldName,
    int TopicId,
    string ZoneName,
    int LevelId,
    string LevelName,
    int LevelNumber,
    int MasteryThreshold,
    bool IsActive,
    IReadOnlyList<int> PrerequisiteIds,
    IReadOnlyList<string> PrerequisiteNames,
    int QuestionCount,
    int PlayersMastered);

public sealed class SkillEditModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Give the skill a name.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "The name must be between 2 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe what the student learns.")]
    [StringLength(500, ErrorMessage = "The description is limited to 500 characters.")]
    public string Description { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Select a zone (topic).")]
    public int TopicId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Select a level.")]
    public int LevelId { get; set; }

    [Range(50, 100, ErrorMessage = "The mastery threshold must be between 50 and 100 %.")]
    public int MasteryThreshold { get; set; } = 80;

    public bool IsActive { get; set; } = true;

    public List<int> PrerequisiteIds { get; set; } = new();
}

public sealed record BossAdminItem(
    int Id,
    string Name,
    string Illustration,
    string WorldName,
    IReadOnlyList<string> SkillNames,
    int MaxHealth,
    int HitsToDefeat,
    int PlayerHearts,
    int RequiredMasteryPercent,
    int RequiredPlayerLevel,
    int XpReward,
    bool IsActive,
    int Battles,
    int Victories,
    int AvailableQuestions,
    int QuestionsNeeded);

public sealed class BossEditModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Give the boss a name.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "The name must be between 2 and 100 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe the boss.")]
    [StringLength(500, ErrorMessage = "The description is limited to 500 characters.")]
    public string Description { get; set; } = string.Empty;

    [Required]
    public string Illustration { get; set; } = Domain.Constants.AdventureArt.DefaultBossArt;

    [Range(1, int.MaxValue, ErrorMessage = "Select a world (category).")]
    public int CategoryId { get; set; }

    [Range(20, 1000, ErrorMessage = "Health must be between 20 and 1000.")]
    public int MaxHealth { get; set; } = 100;

    [Range(3, 15, ErrorMessage = "Hits to defeat must be between 3 and 15.")]
    public int HitsToDefeat { get; set; } = 6;

    [Range(1, 5, ErrorMessage = "Hearts must be between 1 and 5.")]
    public int PlayerHearts { get; set; } = 3;

    [Range(0, 100, ErrorMessage = "The required mastery must be between 0 and 100 %.")]
    public int RequiredMasteryPercent { get; set; } = 50;

    [Range(1, 50, ErrorMessage = "The required level must be between 1 and 50.")]
    public int RequiredPlayerLevel { get; set; } = 1;

    [Range(0, 1000, ErrorMessage = "The XP reward must be between 0 and 1000.")]
    public int XpReward { get; set; } = 100;

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public List<int> SkillIds { get; set; } = new();
}

public sealed record AccessoryAdminItem(
    int Id,
    string Code,
    string Name,
    string Description,
    AccessorySlot Slot,
    string Art,
    AccessoryUnlock UnlockCriteria,
    int Threshold,
    int? BossId,
    string? BossName,
    int DisplayOrder,
    bool IsActive,
    int PlayersUnlocked);

public sealed class AccessoryEditModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Give the accessory a code.")]
    [RegularExpression("^[A-Z0-9_]{2,50}$", ErrorMessage = "Use 2-50 capital letters, digits or underscores.")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Give the accessory a name.")]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Describe the accessory.")]
    [StringLength(300)]
    public string Description { get; set; } = string.Empty;

    public AccessorySlot Slot { get; set; } = AccessorySlot.Hat;

    [Required]
    public string Art { get; set; } = "explorer-hat";

    public AccessoryUnlock UnlockCriteria { get; set; } = AccessoryUnlock.PlayerLevel;

    [Range(1, 10000, ErrorMessage = "The threshold must be at least 1.")]
    public int Threshold { get; set; } = 1;

    public int? BossId { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;
}

public sealed record SkillStat(int SkillId, string SkillName, string ZoneName, int Players, int Mastered, int AverageMastery);

public sealed record BossStat(int BossId, string Name, int Battles, int Victories, int Players);

public sealed class AdventureAdminMetrics
{
    public int Skills { get; init; }
    public int Bosses { get; init; }
    public int Zones { get; init; }
    public int SkillsMasteredTotal { get; init; }
    public int ZonesUnlockedTotal { get; init; }
    public int BossBattles { get; init; }
    public int BossVictories { get; init; }
    public IReadOnlyDictionary<CompanionStage, int> CompanionStages { get; init; } = new Dictionary<CompanionStage, int>();
    public IReadOnlyList<BossStat> BossStats { get; init; } = Array.Empty<BossStat>();
    /// <summary>Most-practised skills with their average mastery among students who tried them.</summary>
    public IReadOnlyList<SkillStat> SkillStats { get; init; } = Array.Empty<SkillStat>();
}
