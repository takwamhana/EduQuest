using EduQuest.Domain.Entities;

namespace EduQuest.Application.Rules;

/// <summary>
/// Simple spaced-repetition schedule.
/// A mistake schedules the question 1 day later. Each correct answer given when the question is
/// due moves it to the next interval (1 → 3 → 7 → 14 days). After <see cref="MasteryStreak"/>
/// consecutive correct reviews the question is mastered. Any mistake restarts the schedule.
/// Correct answers given before the due date are recorded but do not advance the schedule, so
/// mastery cannot be farmed by answering the same question repeatedly in one day.
/// </summary>
public static class SpacedRepetition
{
    public static readonly IReadOnlyList<int> IntervalsInDays = new[] { 1, 3, 7, 14 };
    public const int MasteryStreak = 4;
    public const int MasteredRecheckDays = 30;

    public static bool IsDue(QuestionReview review, DateTime nowUtc) =>
        !review.IsMastered && review.NextReviewDate <= nowUtc;

    public static QuestionReview CreateAfterMistake(string playerId, int questionId, DateTime nowUtc) => new()
    {
        PlayerId = playerId,
        QuestionId = questionId,
        MistakeCount = 1,
        ConsecutiveCorrectAnswers = 0,
        ReviewIntervalDays = IntervalsInDays[0],
        NextReviewDate = nowUtc.AddDays(IntervalsInDays[0]),
        IsMastered = false,
        LastAttemptAt = nowUtc,
        CreatedAt = nowUtc,
        UpdatedAt = nowUtc
    };

    /// <summary>Applies an attempt to an existing review. Returns true when the schedule advanced.</summary>
    public static bool Apply(QuestionReview review, bool isCorrect, DateTime nowUtc)
    {
        review.LastAttemptAt = nowUtc;
        review.UpdatedAt = nowUtc;

        if (!isCorrect)
        {
            review.MistakeCount++;
            review.ConsecutiveCorrectAnswers = 0;
            review.IsMastered = false;
            review.ReviewIntervalDays = IntervalsInDays[0];
            review.NextReviewDate = nowUtc.AddDays(IntervalsInDays[0]);
            return true;
        }

        var wasDue = review.IsMastered || review.NextReviewDate <= nowUtc;
        if (!wasDue)
        {
            return false;
        }

        review.ConsecutiveCorrectAnswers++;
        if (review.ConsecutiveCorrectAnswers >= MasteryStreak)
        {
            review.IsMastered = true;
            review.ReviewIntervalDays = MasteredRecheckDays;
        }
        else
        {
            var index = Math.Min(review.ConsecutiveCorrectAnswers, IntervalsInDays.Count - 1);
            review.ReviewIntervalDays = IntervalsInDays[index];
        }

        review.NextReviewDate = nowUtc.AddDays(review.ReviewIntervalDays);
        return true;
    }

    public static string Status(QuestionReview review, DateTime nowUtc) =>
        review.IsMastered ? "Mastered" : review.NextReviewDate <= nowUtc ? "Due now" : "Scheduled";
}
