using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Rules;

/// <summary>Everything the fox evolution and accessory unlocks depend on.</summary>
public sealed record ProgressMetrics(
    int Xp,
    int PlayerLevel,
    int MissionsCompleted,
    int SkillsMastered,
    int BossesDefeated,
    int TotalStars,
    int LongestStreak,
    IReadOnlySet<int> DefeatedBossIds,
    CompanionStage Stage);

public sealed record StageInfo(CompanionStage Stage, string Name, string Description);

public sealed record RequirementProgress(string Label, int Current, int Target)
{
    public bool Met => Current >= Target;
}

/// <summary>Fox evolution: a stage is reached when every requirement of <see cref="ProgressionSettings"/> is met.</summary>
public static class CompanionRules
{
    public static readonly IReadOnlyList<StageInfo> Stages = new[]
    {
        new StageInfo(CompanionStage.LittleExplorer, "Little Explorer", "A curious little fox cub, ready for its very first adventure."),
        new StageInfo(CompanionStage.BraveAdventurer, "Brave Adventurer", "A confident fox with a travel bag, who has seen many zones and learned many skills."),
        new StageInfo(CompanionStage.LegendaryGuardian, "Legendary Guardian", "A wise, glowing guardian with spirit tails, respected by every boss of the realm.")
    };

    public static StageInfo Info(CompanionStage stage) => Stages.First(item => item.Stage == stage);

    public static ProgressMetrics Metrics(Models.AdventureSnapshot snapshot, CompanionStage stage) => new(
        snapshot.Xp,
        snapshot.PlayerLevel,
        snapshot.MissionsCompleted,
        snapshot.SkillsMastered,
        snapshot.BossesDefeated,
        snapshot.TotalStars,
        snapshot.LongestStreak,
        snapshot.Bosses.Where(boss => boss.Defeated).Select(boss => boss.Id).ToHashSet(),
        stage);

    public static StageRequirement? RequirementFor(CompanionStage stage, ProgressionSettings settings) => stage switch
    {
        CompanionStage.BraveAdventurer => settings.BraveAdventurer,
        CompanionStage.LegendaryGuardian => settings.LegendaryGuardian,
        _ => null
    };

    public static IReadOnlyList<RequirementProgress> Progress(CompanionStage stage, ProgressMetrics metrics, ProgressionSettings settings)
    {
        var requirement = RequirementFor(stage, settings);
        if (requirement is null)
        {
            return Array.Empty<RequirementProgress>();
        }

        var list = new List<RequirementProgress>
        {
            new("XP earned", metrics.Xp, requirement.MinXp),
            new("Missions completed", metrics.MissionsCompleted, requirement.MinMissions),
            new("Skills mastered", metrics.SkillsMastered, requirement.MinSkillsMastered)
        };
        if (requirement.MinBossesDefeated > 0)
        {
            list.Add(new RequirementProgress("Bosses defeated", metrics.BossesDefeated, requirement.MinBossesDefeated));
        }

        return list;
    }

    /// <summary>The highest stage whose requirements (and those of every stage before it) are met.</summary>
    public static CompanionStage StageFor(ProgressMetrics metrics, ProgressionSettings settings)
    {
        var stage = CompanionStage.LittleExplorer;
        foreach (var next in new[] { CompanionStage.BraveAdventurer, CompanionStage.LegendaryGuardian })
        {
            if (!Progress(next, metrics, settings).All(item => item.Met))
            {
                break;
            }
            stage = next;
        }

        return stage;
    }

    public static CompanionStage? NextStage(CompanionStage stage) =>
        stage < CompanionStage.LegendaryGuardian ? stage + 1 : null;

    // --------------------------------------------------------------------------------------------
    // Accessories

    public static int AccessoryProgress(CompanionAccessory accessory, ProgressMetrics metrics) => accessory.UnlockCriteria switch
    {
        AccessoryUnlock.PlayerLevel => metrics.PlayerLevel,
        AccessoryUnlock.TotalStars => metrics.TotalStars,
        AccessoryUnlock.SkillsMastered => metrics.SkillsMastered,
        AccessoryUnlock.BossesDefeated => metrics.BossesDefeated,
        AccessoryUnlock.StreakDays => metrics.LongestStreak,
        AccessoryUnlock.SpecificBoss => accessory.BossId is { } id && metrics.DefeatedBossIds.Contains(id) ? 1 : 0,
        AccessoryUnlock.CompanionStage => (int)metrics.Stage,
        _ => 0
    };

    public static int AccessoryTarget(CompanionAccessory accessory) =>
        accessory.UnlockCriteria == AccessoryUnlock.SpecificBoss ? 1 : Math.Max(1, accessory.Threshold);

    public static bool IsAccessoryEarned(CompanionAccessory accessory, ProgressMetrics metrics) =>
        AccessoryProgress(accessory, metrics) >= AccessoryTarget(accessory);

    public static string UnlockHint(CompanionAccessory accessory, string? bossName = null) => accessory.UnlockCriteria switch
    {
        AccessoryUnlock.PlayerLevel => $"Reach level {accessory.Threshold}",
        AccessoryUnlock.TotalStars => $"Collect {accessory.Threshold} stars",
        AccessoryUnlock.SkillsMastered => accessory.Threshold == 1 ? "Master a skill" : $"Master {accessory.Threshold} skills",
        AccessoryUnlock.BossesDefeated => accessory.Threshold == 1 ? "Defeat a boss" : $"Defeat {accessory.Threshold} bosses",
        AccessoryUnlock.StreakDays => $"Learn {accessory.Threshold} days in a row",
        AccessoryUnlock.SpecificBoss => $"Defeat the {bossName ?? "boss"}",
        AccessoryUnlock.CompanionStage => $"Evolve your fox into a {Info((CompanionStage)Math.Clamp(accessory.Threshold, 1, 3)).Name}",
        _ => "Keep learning"
    };
}
