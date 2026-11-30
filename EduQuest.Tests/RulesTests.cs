using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;
using EduQuest.Web.Endpoints;

namespace EduQuest.Tests;

public class QuestionSelectorTests
{
    [Fact]
    public void Select_prefers_questions_not_seen_recently()
    {
        var eligible = Enumerable.Range(1, 30).ToList();
        var recent = Enumerable.Range(1, 15).ToHashSet();

        var selected = QuestionSelector.Select(eligible, recent, 10, new Random(1));

        Assert.Equal(10, selected.Count);
        Assert.Equal(10, selected.Distinct().Count());
        Assert.All(selected, id => Assert.DoesNotContain(id, recent));
    }

    [Fact]
    public void Select_fills_with_recent_questions_when_the_bank_is_small()
    {
        var eligible = Enumerable.Range(1, 12).ToList();
        var recent = Enumerable.Range(1, 10).ToHashSet();

        var selected = QuestionSelector.Select(eligible, recent, 10, new Random(2));

        Assert.Equal(10, selected.Count);
        Assert.Equal(10, selected.Distinct().Count());
        Assert.Contains(11, selected);
        Assert.Contains(12, selected);
    }

    [Fact]
    public void Select_returns_every_question_when_fewer_than_requested()
    {
        var selected = QuestionSelector.Select(new[] { 4, 5, 6 }, new HashSet<int>(), 10, new Random(3));
        Assert.Equal(new[] { 4, 5, 6 }, selected.OrderBy(id => id));
    }

    [Fact]
    public void Select_returns_nothing_for_an_empty_bank() =>
        Assert.Empty(QuestionSelector.Select(Array.Empty<int>(), new HashSet<int>(), 10, new Random(4)));

    [Fact]
    public void Select_produces_different_orders_across_games()
    {
        var eligible = Enumerable.Range(1, 40).ToList();
        var random = new Random(5);
        var first = QuestionSelector.Select(eligible, new HashSet<int>(), 10, random);
        var second = QuestionSelector.Select(eligible, new HashSet<int>(), 10, random);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Option_order_round_trips() =>
        Assert.Equal(new[] { 9, 3, 7 }, QuestionSelector.ParseOrder(QuestionSelector.SerializeOrder(new[] { 9, 3, 7 })));
}

public class SpacedRepetitionTests
{
    private static readonly DateTime Now = new(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Mistake_schedules_the_first_review_one_day_later()
    {
        var review = SpacedRepetition.CreateAfterMistake("p", 1, Now);
        Assert.Equal(Now.AddDays(1), review.NextReviewDate);
        Assert.Equal(1, review.MistakeCount);
        Assert.False(review.IsMastered);
    }

    [Fact]
    public void Correct_answers_when_due_follow_the_1_3_7_14_schedule_then_mastery()
    {
        var review = SpacedRepetition.CreateAfterMistake("p", 1, Now);
        var expected = new[] { 3, 7, 14 };
        var time = Now;

        foreach (var days in expected)
        {
            time = review.NextReviewDate;
            Assert.True(SpacedRepetition.Apply(review, isCorrect: true, time));
            Assert.Equal(days, review.ReviewIntervalDays);
            Assert.False(review.IsMastered);
        }

        Assert.True(SpacedRepetition.Apply(review, isCorrect: true, review.NextReviewDate));
        Assert.True(review.IsMastered);
    }

    [Fact]
    public void Correct_answer_before_the_due_date_does_not_advance_the_schedule()
    {
        var review = SpacedRepetition.CreateAfterMistake("p", 1, Now);
        Assert.False(SpacedRepetition.Apply(review, isCorrect: true, Now.AddHours(2)));
        Assert.Equal(0, review.ConsecutiveCorrectAnswers);
        Assert.Equal(Now.AddDays(1), review.NextReviewDate);
    }

    [Fact]
    public void Mistake_resets_the_schedule()
    {
        var review = SpacedRepetition.CreateAfterMistake("p", 1, Now);
        SpacedRepetition.Apply(review, true, review.NextReviewDate);
        var later = review.NextReviewDate;

        SpacedRepetition.Apply(review, false, later);

        Assert.Equal(0, review.ConsecutiveCorrectAnswers);
        Assert.Equal(1, review.ReviewIntervalDays);
        Assert.Equal(later.AddDays(1), review.NextReviewDate);
        Assert.Equal(2, review.MistakeCount);
    }
}

public class AdaptiveRulesTests
{
    private static readonly LearningSettings Settings = new();

    [Theory]
    [InlineData(100, PerformanceBand.Excellent)]
    [InlineData(90, PerformanceBand.Excellent)]
    [InlineData(89, PerformanceBand.Good)]
    [InlineData(70, PerformanceBand.Good)]
    [InlineData(69, PerformanceBand.NeedsPractice)]
    [InlineData(50, PerformanceBand.NeedsPractice)]
    [InlineData(49, PerformanceBand.NeedsReview)]
    [InlineData(0, PerformanceBand.NeedsReview)]
    public void Thresholds_match_the_specification(int percent, PerformanceBand expected) =>
        Assert.Equal(expected, AdaptiveRules.Classify(percent, Settings));

    [Fact]
    public void Topics_with_too_few_answers_are_not_classified() =>
        Assert.Equal(PerformanceBand.Unknown, AdaptiveRules.Classify(2, 3, 4, Settings));

    [Fact]
    public void Thresholds_are_configurable()
    {
        var strict = new LearningSettings { HarderChallengeThreshold = 95 };
        Assert.Equal(PerformanceBand.Good, AdaptiveRules.Classify(92, strict));
    }
}

public class XpAndStreakRulesTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(99, 1)]
    [InlineData(100, 2)]
    [InlineData(299, 2)]
    [InlineData(300, 3)]
    [InlineData(1000, 5)]
    public void Level_curve(int xp, int level) => Assert.Equal(level, XpRules.LevelForXp(xp));

    [Fact]
    public void Streak_increases_on_consecutive_days_and_resets_after_a_gap()
    {
        var today = new DateTime(2026, 11, 29);
        Assert.Equal(1, StreakRules.Next(0, null, today));
        Assert.Equal(4, StreakRules.Next(3, today.AddDays(-1), today));
        Assert.Equal(3, StreakRules.Next(3, today, today));
        Assert.Equal(1, StreakRules.Next(5, today.AddDays(-3), today));
        Assert.Equal(0, StreakRules.Current(5, today.AddDays(-2), today));
    }
}

public class SafeLocalUrlTests
{
    [Theory]
    [InlineData("/student/dashboard", "/student/dashboard")]
    [InlineData("/results/5?x=1", "/results/5?x=1")]
    [InlineData("//evil.example", null)]
    [InlineData("/\\evil.example", null)]
    [InlineData("https://evil.example", null)]
    [InlineData("/login", null)]
    [InlineData("/", null)]
    [InlineData("", null)]
    public void Only_site_relative_urls_are_accepted(string input, string? expected) =>
        Assert.Equal(expected, AccountEndpoints.SafeLocalUrl(input));
}

public class GameDtoTests
{
    [Fact]
    public void Options_sent_to_the_page_carry_no_correctness_information()
    {
        var properties = typeof(EduQuest.Application.Models.GameOptionView).GetProperties().Select(p => p.Name);
        Assert.DoesNotContain(properties, name => name.Contains("Correct", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(EduQuest.Application.Models.GameQuestionView).GetProperties(),
            p => p.PropertyType == typeof(AnswerOption) || p.PropertyType == typeof(IEnumerable<AnswerOption>));
    }
}
