using EduQuest.Application.Settings;

namespace EduQuest.Application.Rules;

public enum SkillStatus
{
    Locked = 0,
    NotStarted = 1,
    Learning = 2,
    Practicing = 3,
    Mastered = 4
}

/// <summary>One answer to a question of a skill, from a game, a boss battle or the Revision Room.</summary>
public readonly record struct SkillAttempt(int QuestionId, bool IsCorrect, DateTime AnsweredAt);

public sealed record MasteryResult(int Percent, int Attempts, int CorrectAttempts, int DistinctQuestions, int RequiredQuestions, double RecentAccuracy)
{
    public static readonly MasteryResult Empty = new(0, 0, 0, 0, 0, 0);
}

/// <summary>
/// Skill mastery rule.
/// <para>
/// mastery % = recent accuracy × coverage × 100, where
/// <list type="bullet">
/// <item><b>recent accuracy</b> is the share of correct answers among the last <c>MasteryWindow</c>
/// attempts, each attempt weighing <c>MasteryRecencyDecay</c> times the one after it, so recent
/// answers count most and old mistakes fade;</item>
/// <item><b>coverage</b> is the number of different questions answered divided by
/// <c>MasteryMinimumQuestions</c> (or by the number of questions of the skill if it has fewer),
/// capped at 1, so a single lucky answer can never master a skill.</item>
/// </list>
/// A skill is mastered once it is unlocked and its mastery reaches the skill's threshold. Mastery is
/// earned once: later mistakes lower the percentage but never re-lock the skills that depend on it.
/// </para>
/// </summary>
public static class SkillMasteryRules
{
    public static MasteryResult Compute(IEnumerable<SkillAttempt> attempts, int questionsInSkill, ProgressionSettings settings)
    {
        var ordered = attempts.OrderByDescending(attempt => attempt.AnsweredAt).ToList();
        if (ordered.Count == 0)
        {
            return MasteryResult.Empty;
        }

        var window = ordered.Take(Math.Max(1, settings.MasteryWindow)).ToList();
        var decay = Math.Clamp(settings.MasteryRecencyDecay, 0.01, 1.0);
        double weighted = 0, total = 0, weight = 1;
        foreach (var attempt in window)
        {
            total += weight;
            if (attempt.IsCorrect)
            {
                weighted += weight;
            }
            weight *= decay;
        }

        var accuracy = total == 0 ? 0 : weighted / total;
        var distinct = ordered.Select(attempt => attempt.QuestionId).Distinct().Count();
        var minimum = Math.Max(1, settings.MasteryMinimumQuestions);
        var required = questionsInSkill > 0 ? Math.Min(minimum, questionsInSkill) : minimum;
        var coverage = Math.Min(1.0, distinct / (double)required);

        return new MasteryResult(
            (int)Math.Round(accuracy * coverage * 100, MidpointRounding.AwayFromZero),
            ordered.Count,
            ordered.Count(attempt => attempt.IsCorrect),
            distinct,
            required,
            accuracy);
    }

    public static bool ReachesMastery(MasteryResult mastery, int threshold) =>
        mastery.Attempts > 0 && mastery.Percent >= Math.Clamp(threshold, 1, 100);

    public static SkillStatus Status(bool unlocked, bool mastered, MasteryResult mastery, ProgressionSettings settings)
    {
        if (!unlocked)
        {
            return SkillStatus.Locked;
        }

        if (mastered)
        {
            return SkillStatus.Mastered;
        }

        if (mastery.Attempts == 0)
        {
            return SkillStatus.NotStarted;
        }

        return mastery.Percent >= settings.PracticingPercent ? SkillStatus.Practicing : SkillStatus.Learning;
    }

    public static string Label(SkillStatus status) => status switch
    {
        SkillStatus.Locked => "Locked",
        SkillStatus.NotStarted => "Not started",
        SkillStatus.Learning => "Learning",
        SkillStatus.Practicing => "Practicing",
        SkillStatus.Mastered => "Mastered",
        _ => status.ToString()
    };
}

public enum ZoneStatus
{
    Locked = 0,
    Available = 1,
    InProgress = 2,
    Completed = 3,
    Mastered = 4
}

/// <summary>
/// Zone (topic) status, derived from its skills:
/// Locked until the player level is reached and at least one of its skills is unlocked;
/// Available when nothing has been played yet; InProgress after the first answer;
/// Completed when every skill is at least Practicing; Mastered when every skill is mastered.
/// </summary>
public static class ZoneRules
{
    public static ZoneStatus Status(IReadOnlyCollection<SkillStatus> skills, bool playerLevelReached, bool hasAttempts)
    {
        if (!playerLevelReached)
        {
            return ZoneStatus.Locked;
        }

        if (skills.Count == 0)
        {
            return hasAttempts ? ZoneStatus.InProgress : ZoneStatus.Available;
        }

        if (skills.All(status => status == SkillStatus.Locked))
        {
            return ZoneStatus.Locked;
        }

        if (skills.All(status => status == SkillStatus.Mastered))
        {
            return ZoneStatus.Mastered;
        }

        if (skills.All(status => status is SkillStatus.Practicing or SkillStatus.Mastered))
        {
            return ZoneStatus.Completed;
        }

        return hasAttempts || skills.Any(status => status is SkillStatus.Learning or SkillStatus.Practicing or SkillStatus.Mastered)
            ? ZoneStatus.InProgress
            : ZoneStatus.Available;
    }

    public static string Label(ZoneStatus status) => status switch
    {
        ZoneStatus.Locked => "Locked",
        ZoneStatus.Available => "Available",
        ZoneStatus.InProgress => "In progress",
        ZoneStatus.Completed => "Completed",
        ZoneStatus.Mastered => "Mastered",
        _ => status.ToString()
    };
}

/// <summary>Stars: a mission earns 1, 2 or 3 stars at the 50 / 70 / 90 % thresholds of the learning settings.</summary>
public static class StarRules
{
    public const int MaxStarsPerMission = 3;

    public static int ForPercent(int percent, LearningSettings settings) =>
        percent >= settings.HarderChallengeThreshold ? 3
        : percent >= settings.ContinueThreshold ? 2
        : percent >= settings.TargetedPracticeThreshold ? 1
        : 0;
}
