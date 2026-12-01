using EduQuest.Application.Models;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Interfaces.Services;

/// <summary>
/// The unified progression system: skill mastery, zone unlocking, stars, bosses' access conditions,
/// one-time adventure rewards and the fox's evolution. Everything is computed server-side from the
/// player's persisted answers and rewards.
/// </summary>
public interface IProgressionService
{
    Task<AdventureSnapshot> GetSnapshotAsync(string playerId);

    /// <summary>Null when the player may play this topic at this level; otherwise the reason it is locked.</summary>
    Task<string?> GetMissionLockReasonAsync(string playerId, int topicId, int levelId);

    /// <summary>Topics of the category whose questions at this level the player has unlocked.</summary>
    Task<IReadOnlyCollection<int>> GetPlayableTopicIdsAsync(string playerId, int categoryId, int levelId);

    Task<IReadOnlyList<RewardEventView>> GetRecentRewardsAsync(string playerId, int take = 8);

    /// <summary>Mastery of every skill trained by a session, before and after its answers.</summary>
    Task<IReadOnlyList<SkillChange>> GetSkillChangesAsync(string playerId, int sessionId);

    /// <summary>Records newly mastered skills and unlocked, completed or mastered zones, with their XP. Idempotent.</summary>
    Task ApplyLearningRewardsAsync(string playerId, RewardSummary summary);

    /// <summary>Unlocks earned fox accessories and evolves the fox. Call once the XP balance is final. Idempotent.</summary>
    Task ApplyCompanionRewardsAsync(string playerId, RewardSummary summary);
}

public interface ICompanionService
{
    Task<CompanionView> GetCompanionAsync(string playerId);

    Task RenameAsync(string playerId, string name);

    /// <summary>Equips an accessory the player has unlocked (verified server-side).</summary>
    Task EquipAsync(string playerId, int accessoryId);

    Task UnequipAsync(string playerId, AccessorySlot slot);
}

public interface IBossService
{
    /// <summary>Resumes the player's unfinished battle against this boss, or starts a new one if the boss is unlocked.</summary>
    Task<StartBossResult> StartOrResumeAsync(string playerId, int bossId);

    /// <summary>Null when the battle does not exist or belongs to another player.</summary>
    Task<BossBattleState?> GetBattleAsync(int battleId, string playerId);

    Task<BossAnswerResult> SubmitAnswerAsync(int battleId, int questionId, int selectedOptionId, string playerId);
}

/// <summary>Administration of skills, bosses and fox accessories. Every method requires the Admin role.</summary>
public interface IAdventureAdminService
{
    Task<IReadOnlyList<SkillAdminItem>> GetSkillsAsync(int? categoryId);
    Task<SkillEditModel?> GetSkillAsync(int id);
    Task<int> SaveSkillAsync(SkillEditModel model);
    Task<DeleteResult> DeleteSkillAsync(int id);

    Task<IReadOnlyList<BossAdminItem>> GetBossesAsync();
    Task<BossEditModel?> GetBossAsync(int id);
    Task<int> SaveBossAsync(BossEditModel model);
    Task<DeleteResult> DeleteBossAsync(int id);

    Task<IReadOnlyList<AccessoryAdminItem>> GetAccessoriesAsync();
    Task<int> SaveAccessoryAsync(AccessoryEditModel model);
    Task<DeleteResult> DeleteAccessoryAsync(int id);

    Task<AdventureAdminMetrics> GetMetricsAsync();
}
