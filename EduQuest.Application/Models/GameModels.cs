namespace EduQuest.Application.Models;

/// <summary>An answer option as shown to a student. Deliberately has no IsCorrect flag.</summary>
public sealed record GameOptionView(int Id, string Text);

public sealed record GameQuestionView(
    int QuestionId,
    string Text,
    string? ImageUrl,
    int Points,
    string? TopicName,
    IReadOnlyList<GameOptionView> Options,
    bool HintUsed = false);

/// <summary>Returned only after the server has validated a submitted answer.</summary>
public sealed record AnswerFeedback(
    int QuestionId,
    int SelectedOptionId,
    bool IsCorrect,
    int CorrectOptionId,
    string CorrectOptionText,
    string Explanation,
    int PointsEarned);

public sealed record StartGameResult(int? SessionId, bool Resumed, string? ErrorMessage)
{
    public static StartGameResult Failed(string message) => new(null, false, message);
}

public sealed class GameState
{
    public int SessionId { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string CategoryIcon { get; init; } = string.Empty;
    public int LevelId { get; init; }
    public string LevelName { get; init; } = string.Empty;
    public int? TopicId { get; init; }
    public string? TopicName { get; init; }
    public bool IsCompleted { get; init; }
    public int Score { get; init; }
    public IReadOnlyList<GameQuestionView> Questions { get; init; } = Array.Empty<GameQuestionView>();
    public IReadOnlyDictionary<int, AnswerFeedback> Answers { get; init; } = new Dictionary<int, AnswerFeedback>();
    /// <summary>Zone name when the game is a mission of the adventure map.</summary>
    public string? ZoneName { get; init; }
    /// <summary>Fox hints left in this mission. A hint becomes available after the first mistake.</summary>
    public int HintsRemaining { get; init; }

    public int FirstUnansweredIndex => FirstUnansweredIndexFrom(Answers, 0);

    /// <summary>
    /// The first unanswered question at or after <paramref name="start"/>, wrapping around to earlier
    /// questions; returns Questions.Count when every question has been answered.
    /// </summary>
    public int FirstUnansweredIndexFrom(IReadOnlyDictionary<int, AnswerFeedback> answers, int start)
    {
        for (var i = Math.Max(0, start); i < Questions.Count; i++)
        {
            if (!answers.ContainsKey(Questions[i].QuestionId)) return i;
        }

        for (var i = 0; i < Math.Min(start, Questions.Count); i++)
        {
            if (!answers.ContainsKey(Questions[i].QuestionId)) return i;
        }

        return Questions.Count;
    }
}

public sealed record ReviewedAnswer(
    int Order,
    string QuestionText,
    string? TopicName,
    string? SelectedOptionText,
    string CorrectOptionText,
    bool IsCorrect,
    string Explanation);

public sealed class GameResultView
{
    public int SessionId { get; init; }
    public int CategoryId { get; init; }
    public string CategoryName { get; init; } = string.Empty;
    public string CategoryIcon { get; init; } = string.Empty;
    public int LevelId { get; init; }
    public string LevelName { get; init; } = string.Empty;
    public int? TopicId { get; init; }
    public string? TopicName { get; init; }
    public int Score { get; init; }
    public int CorrectAnswers { get; init; }
    public int TotalQuestions { get; init; }
    public int SuccessPercent { get; init; }
    /// <summary>Stars earned by this game (0-3), from the 50/70/90 % thresholds.</summary>
    public int Stars { get; init; }
    public string? ZoneName { get; init; }
    public int? PreviousBestPercent { get; init; }
    public TimeSpan? Duration { get; init; }
    public int XpEarned { get; init; }
    public string Advice { get; init; } = string.Empty;
    public int? HarderLevelId { get; init; }
    public string? HarderLevelName { get; init; }
    public string? WeakestTopicName { get; init; }
    public int? WeakestTopicId { get; init; }
    public IReadOnlyList<ReviewedAnswer> Answers { get; init; } = Array.Empty<ReviewedAnswer>();
}

public sealed record GameHistoryItem(
    int SessionId,
    string CategoryName,
    string CategoryIcon,
    string LevelName,
    string? TopicName,
    int Score,
    int CorrectAnswers,
    int TotalQuestions,
    int SuccessPercent,
    DateTime StartedAt,
    DateTime? CompletedAt,
    bool IsBossBattle = false,
    int? BossBattleId = null);
