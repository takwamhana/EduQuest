namespace EduQuest.Application.Models;

public sealed record RevisionAttemptView(DateTime When, string? SelectedOptionText, bool IsCorrect, string Source);

public sealed class RevisionItem
{
    public int ReviewId { get; init; }
    public int QuestionId { get; init; }
    public string QuestionText { get; init; } = string.Empty;
    public string CategoryName { get; init; } = string.Empty;
    public string? TopicName { get; init; }
    public string LevelName { get; init; } = string.Empty;
    public string CorrectOptionText { get; init; } = string.Empty;
    public string Explanation { get; init; } = string.Empty;
    public int MistakeCount { get; init; }
    public int ConsecutiveCorrect { get; init; }
    public int IntervalDays { get; init; }
    public DateTime NextReviewDate { get; init; }
    public DateTime? LastAttemptAt { get; init; }
    public bool IsMastered { get; init; }
    public bool IsDue { get; init; }
    public string Status { get; init; } = string.Empty;
    public IReadOnlyList<RevisionAttemptView> Attempts { get; init; } = Array.Empty<RevisionAttemptView>();
}

public sealed record TopicMistakes(string TopicName, string CategoryName, int Mistakes, int OpenReviews);

public sealed class RevisionRoomView
{
    public int DueCount { get; init; }
    public int ScheduledCount { get; init; }
    public int MasteredCount { get; init; }
    public IReadOnlyList<RevisionItem> Items { get; init; } = Array.Empty<RevisionItem>();
    public IReadOnlyList<TopicMistakes> TopicsNeedingAttention { get; init; } = Array.Empty<TopicMistakes>();
}

public sealed record RevisionPracticeQuestion(
    int ReviewId,
    int RemainingDue,
    string CategoryName,
    string? TopicName,
    string LevelName,
    GameQuestionView Question);

public sealed record RevisionAnswerResult(AnswerFeedback Feedback, bool Mastered, DateTime NextReviewDate, int XpEarned);
