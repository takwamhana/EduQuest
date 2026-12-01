namespace EduQuest.Domain.Entities;

public enum CompanionStage
{
    LittleExplorer = 1,
    BraveAdventurer = 2,
    LegendaryGuardian = 3
}

/// <summary>The fox companion of one player. Created on first use; one per player.</summary>
public class PlayerCompanion
{
    public int Id { get; set; }

    public string PlayerId { get; set; } = string.Empty;

    public string Name { get; set; } = "Pip";

    /// <summary>Highest stage reached. A stage is never lost.</summary>
    public CompanionStage Stage { get; set; } = CompanionStage.LittleExplorer;

    public DateTime? EvolvedAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Equipped accessories, one per slot. Ownership is checked server-side before equipping.

    public int? HatId { get; set; }

    public int? ScarfId { get; set; }

    public int? EffectId { get; set; }

    public int? FurId { get; set; }

    public CompanionAccessory? Hat { get; set; }

    public CompanionAccessory? Scarf { get; set; }

    public CompanionAccessory? Effect { get; set; }

    public CompanionAccessory? Fur { get; set; }
}

public enum AccessorySlot
{
    Hat = 1,
    Scarf = 2,
    Effect = 3,
    Fur = 4
}

public enum AccessoryUnlock
{
    PlayerLevel = 1,
    TotalStars = 2,
    SkillsMastered = 3,
    BossesDefeated = 4,
    StreakDays = 5,
    /// <summary>Defeat the boss given by <see cref="CompanionAccessory.BossId"/>.</summary>
    SpecificBoss = 6,
    CompanionStage = 7
}

/// <summary>A cosmetic item for the fox, unlocked by a real achievement.</summary>
public class CompanionAccessory
{
    public int Id { get; set; }

    /// <summary>Stable key used by the seeder.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public AccessorySlot Slot { get; set; }

    /// <summary>Visual key drawn by the fox illustration (see <see cref="Constants.AdventureArt.AccessoryArt"/>).</summary>
    public string Art { get; set; } = string.Empty;

    public AccessoryUnlock UnlockCriteria { get; set; }

    public int Threshold { get; set; }

    public int? BossId { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsActive { get; set; } = true;

    public Boss? Boss { get; set; }
}

public enum RewardKind
{
    SkillMastered = 1,
    ZoneUnlocked = 2,
    ZoneCompleted = 3,
    ZoneMastered = 4,
    BossDefeated = 5,
    AccessoryUnlocked = 6,
    CompanionEvolved = 7
}

/// <summary>
/// A one-time progression event (skill mastered, zone unlocked, boss defeated...). The unique
/// (PlayerId, Kind, ReferenceId) index guarantees each event, and its reward, happens only once.
/// </summary>
public class PlayerReward
{
    public int Id { get; set; }

    public string PlayerId { get; set; } = string.Empty;

    public RewardKind Kind { get; set; }

    /// <summary>Id of the skill, topic, boss or accessory, or the companion stage number.</summary>
    public int ReferenceId { get; set; }

    public string Title { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
