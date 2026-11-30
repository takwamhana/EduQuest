using EduQuest.Application.Settings;

namespace EduQuest.Application.Rules;

public enum PerformanceBand
{
    /// <summary>Not enough answers to judge.</summary>
    Unknown = 0,
    /// <summary>90–100 %: ready for a harder challenge.</summary>
    Excellent = 1,
    /// <summary>70–89 %: continue at the current difficulty.</summary>
    Good = 2,
    /// <summary>50–69 %: targeted practice recommended.</summary>
    NeedsPractice = 3,
    /// <summary>Below 50 %: review explanations and practise again.</summary>
    NeedsReview = 4
}

/// <summary>Rule-based performance classification. All thresholds come from <see cref="LearningSettings"/>.</summary>
public static class AdaptiveRules
{
    public static int Percent(int correct, int total) =>
        total <= 0 ? 0 : (int)Math.Round(correct * 100.0 / total, MidpointRounding.AwayFromZero);

    public static PerformanceBand Classify(int percent, LearningSettings settings)
    {
        if (percent >= settings.HarderChallengeThreshold) return PerformanceBand.Excellent;
        if (percent >= settings.ContinueThreshold) return PerformanceBand.Good;
        if (percent >= settings.TargetedPracticeThreshold) return PerformanceBand.NeedsPractice;
        return PerformanceBand.NeedsReview;
    }

    public static PerformanceBand Classify(int correct, int total, int minimumAnswers, LearningSettings settings) =>
        total < Math.Max(1, minimumAnswers) ? PerformanceBand.Unknown : Classify(Percent(correct, total), settings);

    public static string Label(PerformanceBand band) => band switch
    {
        PerformanceBand.Excellent => "Mastered",
        PerformanceBand.Good => "On track",
        PerformanceBand.NeedsPractice => "Needs practice",
        PerformanceBand.NeedsReview => "Needs review",
        _ => "Not enough data"
    };

    /// <summary>Advice after a single game, based on its success rate.</summary>
    public static string GameAdvice(PerformanceBand band, bool hasHarderLevel) => band switch
    {
        PerformanceBand.Excellent when hasHarderLevel => "Outstanding! You are ready for a harder challenge.",
        PerformanceBand.Excellent => "Outstanding! You have mastered the hardest level. Try another topic to keep growing.",
        PerformanceBand.Good => "Good work. Keep practising at this difficulty to consolidate your skills.",
        PerformanceBand.NeedsPractice => "You are getting there. Some targeted practice on your weaker topics will help.",
        _ => "Review the explanations below, then practise this level again."
    };
}
