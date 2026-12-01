namespace EduQuest.Domain.Entities;

/// <summary>A boss challenge. Its questions come from the skills it is linked to.</summary>
public class Boss
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>Illustration key (see <see cref="Constants.AdventureArt.BossArt"/>).</summary>
    public string Illustration { get; set; } = Constants.AdventureArt.DefaultBossArt;

    public int CategoryId { get; set; }

    /// <summary>Health points of the boss at the start of a battle.</summary>
    public int MaxHealth { get; set; } = 100;

    /// <summary>Correct answers needed to defeat the boss without combo bonuses.</summary>
    public int HitsToDefeat { get; set; } = 6;

    /// <summary>Mistakes the player may make: the battle is lost when the hearts run out.</summary>
    public int PlayerHearts { get; set; } = 3;

    /// <summary>Access condition: every linked skill must be unlocked and reach this mastery (%).</summary>
    public int RequiredMasteryPercent { get; set; } = 50;

    /// <summary>Access condition: minimum player level.</summary>
    public int RequiredPlayerLevel { get; set; } = 1;

    /// <summary>XP granted for the first victory only.</summary>
    public int XpReward { get; set; } = 100;

    public bool IsActive { get; set; } = true;

    public int DisplayOrder { get; set; }

    public Category Category { get; set; } = null!;

    public ICollection<BossSkill> Skills { get; set; } = new List<BossSkill>();
}

public class BossSkill
{
    public int BossId { get; set; }

    public int SkillId { get; set; }

    public Boss Boss { get; set; } = null!;

    public Skill Skill { get; set; } = null!;
}

public enum BossBattleOutcome
{
    InProgress = 0,
    Victory = 1,
    Defeat = 2
}

/// <summary>
/// One fight against a boss. Questions, their order and the answers live in the linked
/// <see cref="GameSession"/>; the health, hearts and outcome stored here are a snapshot that the
/// server recomputes from those answers after every validation.
/// </summary>
public class BossBattle
{
    public int Id { get; set; }

    public int BossId { get; set; }

    public string PlayerId { get; set; } = string.Empty;

    public int GameSessionId { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public BossBattleOutcome Outcome { get; set; } = BossBattleOutcome.InProgress;

    public int BossHealth { get; set; }

    public int HeartsLeft { get; set; }

    /// <summary>0 until won; then 1 to 3 depending on the hearts left.</summary>
    public int Stars { get; set; }

    public Boss Boss { get; set; } = null!;

    public GameSession GameSession { get; set; } = null!;
}
