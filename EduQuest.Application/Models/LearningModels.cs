using EduQuest.Application.Rules;

namespace EduQuest.Application.Models;

public sealed record TopicPerformance(
    int TopicId,
    string TopicName,
    int CategoryId,
    string CategoryName,
    int Answered,
    int Correct,
    int Percent,
    PerformanceBand Band,
    int? RecentPercent,
    int? EarlierPercent)
{
    public string BandLabel => AdaptiveRules.Label(Band);

    /// <summary>Positive when the last answers are better than the earlier ones.</summary>
    public int? Trend => RecentPercent is { } recent && EarlierPercent is { } earlier ? recent - earlier : null;
}

public sealed record CategoryProgress(
    int CategoryId,
    string CategoryName,
    string Icon,
    int GamesCompleted,
    int Answered,
    int Correct,
    int Percent,
    int TopicsTotal,
    int TopicsMastered);

public enum RecommendationKind
{
    Revision,
    HarderChallenge,
    TargetedPractice,
    ReviewExplanations,
    Continue,
    GetStarted
}

public sealed record Recommendation(
    RecommendationKind Kind,
    string Icon,
    string Title,
    string Message,
    string ActionLabel,
    string ActionUrl);

public sealed record RecentActivity(
    DateTime When,
    string Icon,
    string Description,
    string? Url);

public sealed class StudentDashboardMetrics
{
    public string DisplayName { get; set; } = string.Empty;
    public int TotalGames { get; set; }
    public int TotalQuestionsAnswered { get; set; }
    public int CorrectAnswers { get; set; }
    public int SuccessRate { get; set; }
    public int XpPoints { get; set; }
    public int Level { get; set; } = 1;
    public string LevelTitle { get; set; } = string.Empty;
    public int XpIntoLevel { get; set; }
    public int XpForNextLevel { get; set; }
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
    public int EarnedBadges { get; set; }
    public int DueReviews { get; set; }
    public int QuestionsMastered { get; set; }
    public IReadOnlyList<CategoryProgress> Categories { get; set; } = Array.Empty<CategoryProgress>();
    public IReadOnlyList<TopicPerformance> Topics { get; set; } = Array.Empty<TopicPerformance>();
    public IReadOnlyList<TopicPerformance> StrongestTopics { get; set; } = Array.Empty<TopicPerformance>();
    public IReadOnlyList<TopicPerformance> WeakestTopics { get; set; } = Array.Empty<TopicPerformance>();
    public IReadOnlyList<Recommendation> Recommendations { get; set; } = Array.Empty<Recommendation>();
    public IReadOnlyList<RecentActivity> RecentActivity { get; set; } = Array.Empty<RecentActivity>();
    public IReadOnlyList<DailyQuestView> DailyQuests { get; set; } = Array.Empty<DailyQuestView>();
}

public sealed record CategoryQuestionCount(int CategoryId, string CategoryName, int Active, int Inactive);

public sealed record MissedQuestion(int QuestionId, string Text, string CategoryName, int Answered, int Wrong, int WrongPercent);

public sealed record DailyActivity(DateTime Day, int GamesCompleted, int Answers);

public sealed class AdminDashboardMetrics
{
    public int RegisteredStudents { get; set; }
    public int ActiveStudentsLast7Days { get; set; }
    public int Categories { get; set; }
    public int Topics { get; set; }
    public int Questions { get; set; }
    public int ActiveQuestions { get; set; }
    public int CompletedGames { get; set; }
    public int TotalAnswers { get; set; }
    public int OverallSuccessRate { get; set; }
    public int DueReviews { get; set; }
    public IReadOnlyList<CategoryQuestionCount> QuestionsByCategory { get; set; } = Array.Empty<CategoryQuestionCount>();
    public IReadOnlyList<MissedQuestion> MostMissedQuestions { get; set; } = Array.Empty<MissedQuestion>();
    public IReadOnlyList<DailyActivity> Last7Days { get; set; } = Array.Empty<DailyActivity>();
}
