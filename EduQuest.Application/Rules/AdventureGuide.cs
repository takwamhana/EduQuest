using EduQuest.Application.Models;

namespace EduQuest.Application.Rules;

public enum SuggestionKind
{
    FinishSkill,
    TrainWeakSkill,
    NewSkill,
    Boss
}

public sealed record MissionSuggestion(SuggestionKind Kind, string Title, string Message, string Url, string ActionLabel, SkillView? Skill, BossView? Boss);

/// <summary>
/// Picks the next missions from the adventure snapshot, with transparent rules:
/// <list type="number">
/// <item>Main mission: the unlocked, not yet mastered skill closest to mastery (Practicing first),
/// otherwise the first new skill on the path.</item>
/// <item>A boss whose conditions are met and that has not been defeated yet.</item>
/// <item>The weakest skill being learnt (lowest mastery) — targeted practice.</item>
/// <item>New skills that just became available.</item>
/// </list>
/// </summary>
public static class AdventureGuide
{
    public static IReadOnlyList<MissionSuggestion> Suggest(AdventureSnapshot snapshot, int max = 4)
    {
        var result = new List<MissionSuggestion>();
        var used = new HashSet<int>();
        var skills = snapshot.Skills.Where(skill => skill.Unlocked && skill.QuestionsAvailable > 0).ToList();

        void AddSkill(SuggestionKind kind, SkillView skill, string title, string message, string label)
        {
            if (used.Add(skill.Id))
            {
                result.Add(new MissionSuggestion(kind, title, message, skill.MissionUrl, label, skill, null));
            }
        }

        var inProgress = skills
            .Where(skill => skill.Status is SkillStatus.Practicing or SkillStatus.Learning)
            .OrderByDescending(skill => skill.Status)
            .ThenByDescending(skill => skill.MasteryPercent)
            .FirstOrDefault();
        var firstNew = skills.FirstOrDefault(skill => skill.Status == SkillStatus.NotStarted);

        if (inProgress is not null)
        {
            AddSkill(SuggestionKind.FinishSkill, inProgress, $"Master {inProgress.Name}",
                $"{inProgress.ZoneName} · {inProgress.MasteryPercent}% mastered — {Math.Max(0, inProgress.MasteryThreshold - inProgress.MasteryPercent)}% to go.",
                "Continue the mission");
        }
        else if (firstNew is not null)
        {
            AddSkill(SuggestionKind.NewSkill, firstNew, $"Start {firstNew.Name}", $"A new mission in {firstNew.ZoneName}: {firstNew.Description}", "Start the mission");
        }

        var boss = snapshot.Bosses.FirstOrDefault(item => item.Unlocked && !item.Defeated);
        if (boss is not null)
        {
            result.Add(new MissionSuggestion(SuggestionKind.Boss, $"Challenge the {boss.Name}", $"Your skills are ready. Defeat it in {boss.WorldName} for +{boss.XpReward} XP.",
                $"/student/bosses#boss-{boss.Id}", "Face the boss", null, boss));
        }

        var weakest = skills
            .Where(skill => skill.Status == SkillStatus.Learning && skill.Mastery.Attempts >= 4)
            .OrderBy(skill => skill.MasteryPercent)
            .FirstOrDefault();
        if (weakest is not null)
        {
            AddSkill(SuggestionKind.TrainWeakSkill, weakest, $"Train {weakest.Name}", $"Only {weakest.MasteryPercent}% so far in {weakest.ZoneName}. A short mission will help it stick.", "Practise");
        }

        foreach (var skill in skills.Where(skill => skill.Status == SkillStatus.NotStarted))
        {
            if (result.Count >= max) break;
            AddSkill(SuggestionKind.NewSkill, skill, $"Discover {skill.Name}", $"{skill.ZoneName} · {skill.Description}", "Start");
        }

        return result.Take(max).ToList();
    }
}
