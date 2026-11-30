using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>
/// Learning analytics computed from real activity. Topic insights and recommendations follow the
/// transparent thresholds in <see cref="LearningSettings"/>; nothing here is estimated or invented.
/// </summary>
public class AnalyticsService : IAnalyticsService
{
    private const int RecentWindow = 10;

    private readonly EduQuestDbContext _context;
    private readonly IGamificationService _gamificationService;
    private readonly ICurrentUserService _currentUser;
    private readonly LearningSettings _settings;

    public AnalyticsService(
        EduQuestDbContext context,
        IGamificationService gamificationService,
        ICurrentUserService currentUser,
        LearningSettings settings)
    {
        _context = context;
        _gamificationService = gamificationService;
        _currentUser = currentUser;
        _settings = settings;
    }

    public async Task<StudentDashboardMetrics> GetStudentMetricsAsync(string playerId)
    {
        var data = await LoadLearningDataAsync(playerId);
        var topics = BuildTopicPerformance(data, null);
        var progress = await _gamificationService.GetProgressAsync(playerId);
        var now = DateTime.UtcNow;

        var dueReviews = await _context.QuestionReviews.CountAsync(review =>
            review.PlayerId == playerId && !review.IsMastered && review.NextReviewDate <= now && review.Question.IsActive);
        var mastered = await _context.QuestionReviews.CountAsync(review => review.PlayerId == playerId && review.IsMastered);
        var badges = await _context.UserBadges.CountAsync(badge => badge.PlayerId == playerId);
        var displayName = await _context.Users.Where(user => user.Id == playerId).Select(user => user.DisplayName).FirstOrDefaultAsync();

        var categories = data.Categories
            .Select(category =>
            {
                var answers = data.Answers.Where(answer => answer.CategoryId == category.Id).ToList();
                var correct = answers.Count(answer => answer.IsCorrect);
                return new CategoryProgress(
                    category.Id,
                    category.Name,
                    category.Icon,
                    data.Sessions.Count(session => session.CategoryId == category.Id),
                    answers.Count,
                    correct,
                    AdaptiveRules.Percent(correct, answers.Count),
                    category.TopicCount,
                    topics.Count(topic => topic.CategoryId == category.Id && topic.Band == PerformanceBand.Excellent));
            })
            .ToList();

        var recentActivity = data.Sessions
            .OrderByDescending(session => session.CompletedAt)
            .Take(6)
            .Select(session => new RecentActivity(
                session.CompletedAt,
                session.CategoryIcon,
                $"{session.CategoryName} · {session.LevelName}{(session.TopicName is null ? "" : $" · {session.TopicName}")} — {session.CorrectAnswers}/{session.TotalQuestions} correct",
                $"/results/{session.Id}"))
            .Concat(await _context.UserBadges.AsNoTracking()
                .Where(badge => badge.PlayerId == playerId)
                .OrderByDescending(badge => badge.EarnedAt)
                .Take(3)
                .Select(badge => new RecentActivity(badge.EarnedAt, badge.Badge.Icon, "Earned the badge " + badge.Badge.Name, "/student/achievements"))
                .ToListAsync())
            .OrderByDescending(activity => activity.When)
            .Take(6)
            .ToList();

        var totalAnswers = data.Answers.Count;
        var totalCorrect = data.Answers.Count(answer => answer.IsCorrect);

        return new StudentDashboardMetrics
        {
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Explorer" : displayName,
            TotalGames = data.Sessions.Count,
            TotalQuestionsAnswered = totalAnswers,
            CorrectAnswers = totalCorrect,
            SuccessRate = AdaptiveRules.Percent(totalCorrect, totalAnswers),
            XpPoints = progress.XpPoints,
            Level = progress.Level,
            LevelTitle = progress.LevelTitle,
            XpIntoLevel = progress.XpIntoLevel,
            XpForNextLevel = progress.XpForNextLevel,
            CurrentStreak = progress.CurrentStreak,
            LongestStreak = progress.LongestStreak,
            EarnedBadges = badges,
            DueReviews = dueReviews,
            QuestionsMastered = mastered,
            Categories = categories,
            Topics = topics,
            StrongestTopics = topics
                .Where(topic => topic.Band is PerformanceBand.Excellent or PerformanceBand.Good)
                .OrderByDescending(topic => topic.Percent).ThenByDescending(topic => topic.Answered)
                .Take(3).ToList(),
            WeakestTopics = topics
                .Where(topic => topic.Band is PerformanceBand.NeedsPractice or PerformanceBand.NeedsReview)
                .OrderBy(topic => topic.Percent).ThenByDescending(topic => topic.Answered)
                .Take(3).ToList(),
            Recommendations = await BuildRecommendationsAsync(data, topics, dueReviews, 4),
            RecentActivity = recentActivity,
            DailyQuests = await _gamificationService.GetDailyQuestsAsync(playerId)
        };
    }

    public async Task<IReadOnlyList<TopicPerformance>> GetTopicPerformanceAsync(string playerId, int? categoryId = null)
    {
        var data = await LoadLearningDataAsync(playerId);
        return BuildTopicPerformance(data, categoryId);
    }

    public async Task<IReadOnlyList<Recommendation>> GetRecommendationsAsync(string playerId, int max = 4)
    {
        var data = await LoadLearningDataAsync(playerId);
        var now = DateTime.UtcNow;
        var due = await _context.QuestionReviews.CountAsync(review =>
            review.PlayerId == playerId && !review.IsMastered && review.NextReviewDate <= now && review.Question.IsActive);
        return await BuildRecommendationsAsync(data, BuildTopicPerformance(data, null), due, max);
    }

    public async Task<AdminDashboardMetrics> GetAdminMetricsAsync()
    {
        await _currentUser.EnsureInRoleAsync(Roles.Admin);

        var now = DateTime.UtcNow;
        var weekStart = now.Date.AddDays(-6);

        var studentRoleId = await _context.Roles.Where(role => role.Name == Roles.Student).Select(role => role.Id).FirstOrDefaultAsync();
        var students = studentRoleId is null ? 0 : await _context.UserRoles.CountAsync(link => link.RoleId == studentRoleId);

        var activePlayers = await _context.GameSessions.Where(session => session.StartedAt >= weekStart).Select(session => session.PlayerId)
            .Union(_context.RevisionAttempts.Where(attempt => attempt.AttemptedAt >= weekStart).Select(attempt => attempt.PlayerId))
            .Distinct()
            .CountAsync();

        var totalAnswers = await _context.SessionAnswers.CountAsync();
        var correctAnswers = await _context.SessionAnswers.CountAsync(answer => answer.IsCorrect);

        var byCategory = await _context.Categories.AsNoTracking()
            .OrderBy(category => category.Name)
            .Select(category => new CategoryQuestionCount(
                category.Id,
                category.Name,
                category.Questions.Count(question => question.IsActive),
                category.Questions.Count(question => !question.IsActive)))
            .ToListAsync();

        var missed = await _context.SessionAnswers
            .GroupBy(answer => answer.QuestionId)
            .Select(group => new { QuestionId = group.Key, Answered = group.Count(), Wrong = group.Count(answer => !answer.IsCorrect) })
            .Where(row => row.Answered >= 3 && row.Wrong > 0)
            .OrderByDescending(row => row.Wrong * 1.0 / row.Answered)
            .ThenByDescending(row => row.Answered)
            .Take(5)
            .ToListAsync();

        var missedIds = missed.Select(row => row.QuestionId).ToList();
        var missedText = await _context.Questions.AsNoTracking()
            .Where(question => missedIds.Contains(question.Id))
            .Select(question => new { question.Id, question.Text, Category = question.Category.Name })
            .ToDictionaryAsync(question => question.Id);

        var completedThisWeek = await _context.GameSessions
            .Where(session => session.CompletedAt >= weekStart)
            .Select(session => session.CompletedAt!.Value)
            .ToListAsync();
        var answersThisWeek = await _context.SessionAnswers
            .Where(answer => answer.AnsweredAt >= weekStart)
            .Select(answer => answer.AnsweredAt)
            .ToListAsync();

        return new AdminDashboardMetrics
        {
            RegisteredStudents = students,
            ActiveStudentsLast7Days = activePlayers,
            Categories = await _context.Categories.CountAsync(),
            Topics = await _context.Topics.CountAsync(),
            Questions = await _context.Questions.CountAsync(),
            ActiveQuestions = await _context.Questions.CountAsync(question => question.IsActive),
            CompletedGames = await _context.GameSessions.CountAsync(session => session.CompletedAt != null),
            TotalAnswers = totalAnswers,
            OverallSuccessRate = AdaptiveRules.Percent(correctAnswers, totalAnswers),
            DueReviews = await _context.QuestionReviews.CountAsync(review => !review.IsMastered && review.NextReviewDate <= now),
            QuestionsByCategory = byCategory,
            MostMissedQuestions = missed
                .Where(row => missedText.ContainsKey(row.QuestionId))
                .Select(row => new MissedQuestion(
                    row.QuestionId,
                    missedText[row.QuestionId].Text,
                    missedText[row.QuestionId].Category,
                    row.Answered,
                    row.Wrong,
                    AdaptiveRules.Percent(row.Wrong, row.Answered)))
                .ToList(),
            Last7Days = Enumerable.Range(0, 7)
                .Select(offset => weekStart.AddDays(offset))
                .Select(day => new DailyActivity(
                    day,
                    completedThisWeek.Count(at => at.Date == day),
                    answersThisWeek.Count(at => at.Date == day)))
                .ToList()
        };
    }

    // ------------------------------------------------------------------------------------------

    private async Task<LearningData> LoadLearningDataAsync(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("A signed-in student is required.");
        }

        var answers = await _context.SessionAnswers.AsNoTracking()
            .Where(answer => answer.GameSession.PlayerId == playerId)
            .OrderBy(answer => answer.AnsweredAt)
            .Select(answer => new AnswerFact(
                answer.QuestionId,
                answer.Question.CategoryId,
                answer.Question.TopicId,
                answer.Question.LevelId,
                answer.IsCorrect,
                answer.AnsweredAt))
            .ToListAsync();

        var sessions = await _context.GameSessions.AsNoTracking()
            .Where(session => session.PlayerId == playerId && session.CompletedAt != null)
            .Select(session => new SessionFact(
                session.Id,
                session.CategoryId,
                session.Category.Name,
                session.Category.Icon,
                session.LevelId,
                session.Level.Name,
                session.Level.LevelNumber,
                session.TopicId,
                session.Topic != null ? session.Topic.Name : null,
                session.CorrectAnswers,
                session.TotalQuestions,
                session.CompletedAt!.Value))
            .ToListAsync();

        var categories = await _context.Categories.AsNoTracking()
            .Where(category => category.IsActive)
            .OrderBy(category => category.Name)
            .Select(category => new CategoryFact(category.Id, category.Name, category.Icon, category.Topics.Count(topic => topic.IsActive)))
            .ToListAsync();

        var topicNames = await _context.Topics.AsNoTracking()
            .Where(topic => topic.IsActive && topic.Category.IsActive)
            .Select(topic => new TopicFact(topic.Id, topic.Name, topic.CategoryId, topic.Category.Name))
            .ToDictionaryAsync(topic => topic.Id);

        var levels = await _context.Levels.AsNoTracking()
            .OrderBy(level => level.LevelNumber)
            .Select(level => new LevelFact(level.Id, level.Name, level.LevelNumber))
            .ToListAsync();

        return new LearningData(answers, sessions, categories, topicNames, levels);
    }

    private List<TopicPerformance> BuildTopicPerformance(LearningData data, int? categoryId)
    {
        var minimum = _settings.MinimumAnswersForTopicInsight;

        return data.Answers
            .Where(answer => answer.TopicId.HasValue && data.Topics.ContainsKey(answer.TopicId.Value))
            .Where(answer => categoryId == null || answer.CategoryId == categoryId)
            .GroupBy(answer => answer.TopicId!.Value)
            .Select(group =>
            {
                var topic = data.Topics[group.Key];
                var ordered = group.ToList(); // already ordered by AnsweredAt
                var correct = ordered.Count(answer => answer.IsCorrect);

                int? recent = null, earlier = null;
                if (ordered.Count >= RecentWindow + minimum)
                {
                    var last = ordered.Skip(ordered.Count - RecentWindow).ToList();
                    var before = ordered.Take(ordered.Count - RecentWindow).ToList();
                    recent = AdaptiveRules.Percent(last.Count(answer => answer.IsCorrect), last.Count);
                    earlier = AdaptiveRules.Percent(before.Count(answer => answer.IsCorrect), before.Count);
                }

                return new TopicPerformance(
                    topic.Id,
                    topic.Name,
                    topic.CategoryId,
                    topic.CategoryName,
                    ordered.Count,
                    correct,
                    AdaptiveRules.Percent(correct, ordered.Count),
                    AdaptiveRules.Classify(correct, ordered.Count, minimum, _settings),
                    recent,
                    earlier);
            })
            .OrderBy(topic => topic.CategoryName)
            .ThenBy(topic => topic.TopicName)
            .ToList();
    }

    private Task<IReadOnlyList<Recommendation>> BuildRecommendationsAsync(
        LearningData data,
        IReadOnlyList<TopicPerformance> topics,
        int dueReviews,
        int max)
    {
        var result = new List<Recommendation>();

        if (dueReviews > 0)
        {
            result.Add(new Recommendation(RecommendationKind.Revision, "🔁",
                "Revision time",
                $"You have {dueReviews} question{(dueReviews == 1 ? "" : "s")} waiting for revision.",
                "Start revising", "/revision/practice"));
        }

        if (data.Sessions.Count == 0 && data.Answers.Count == 0)
        {
            result.Add(new Recommendation(RecommendationKind.GetStarted, "🚀",
                "Start your first adventure",
                "Pick a subject and play a short game. Your recommendations will adapt to your results.",
                "Choose a subject", "/student/play"));
            return Task.FromResult<IReadOnlyList<Recommendation>>(result.Take(max).ToList());
        }

        foreach (var topic in topics.Where(item => item.Band == PerformanceBand.NeedsReview).OrderBy(item => item.Percent).Take(2))
        {
            result.Add(new Recommendation(RecommendationKind.ReviewExplanations, "📖",
                $"Review {topic.TopicName}",
                $"Your success rate in {topic.TopicName} is {topic.Percent}%. Read the explanations of your mistakes, then practise again.",
                "Practise " + topic.TopicName, PracticeUrl(data, topic, harder: false) ?? $"/category/{topic.CategoryId}"));
        }

        foreach (var topic in topics.Where(item => item.Band == PerformanceBand.NeedsPractice).OrderBy(item => item.Percent).Take(2))
        {
            result.Add(new Recommendation(RecommendationKind.TargetedPractice, "🎯",
                $"Practise {topic.TopicName}",
                $"Practise {topic.TopicName} to improve your {topic.CategoryName} performance ({topic.Percent}% so far).",
                "Practise " + topic.TopicName, PracticeUrl(data, topic, harder: false) ?? $"/category/{topic.CategoryId}"));
        }

        foreach (var topic in topics.Where(item => item.Band == PerformanceBand.Excellent).OrderByDescending(item => item.Answered))
        {
            var url = PracticeUrl(data, topic, harder: true);
            if (url is null)
            {
                continue;
            }

            result.Add(new Recommendation(RecommendationKind.HarderChallenge, "🚀",
                $"Ready for a harder {topic.TopicName} challenge",
                $"You answer {topic.Percent}% of {topic.TopicName} questions correctly. Try the next difficulty level.",
                "Take the challenge", url));
            break;
        }

        if (result.Count == 0)
        {
            result.Add(new Recommendation(RecommendationKind.Continue, "✨",
                "Keep going",
                "You are progressing steadily. Play another game to strengthen your skills and keep your streak alive.",
                "Play a game", "/student/play"));
        }

        return Task.FromResult<IReadOnlyList<Recommendation>>(result.Take(max).ToList());
    }

    /// <summary>
    /// A topic-focused game link at the level the student practises most in that topic, or the next
    /// harder level when <paramref name="harder"/> is set (null if there is no harder level).
    /// </summary>
    private static string? PracticeUrl(LearningData data, TopicPerformance topic, bool harder)
    {
        var levelId = data.Answers
            .Where(answer => answer.TopicId == topic.TopicId)
            .GroupBy(answer => answer.LevelId)
            .OrderByDescending(group => group.Count())
            .Select(group => group.Key)
            .FirstOrDefault();

        var level = data.Levels.FirstOrDefault(item => item.Id == levelId) ?? data.Levels.FirstOrDefault();
        if (level is null)
        {
            return harder ? null : $"/category/{topic.CategoryId}";
        }

        if (harder)
        {
            level = data.Levels.FirstOrDefault(item => item.LevelNumber > level.LevelNumber);
            if (level is null)
            {
                return null;
            }
        }

        return $"/game/{topic.CategoryId}/{level.Id}?topic={topic.TopicId}";
    }

    private sealed record AnswerFact(int QuestionId, int CategoryId, int? TopicId, int LevelId, bool IsCorrect, DateTime AnsweredAt);

    private sealed record SessionFact(
        int Id, int CategoryId, string CategoryName, string CategoryIcon, int LevelId, string LevelName, int LevelNumber,
        int? TopicId, string? TopicName, int CorrectAnswers, int TotalQuestions, DateTime CompletedAt);

    private sealed record CategoryFact(int Id, string Name, string Icon, int TopicCount);

    private sealed record TopicFact(int Id, string Name, int CategoryId, string CategoryName);

    private sealed record LevelFact(int Id, string Name, int LevelNumber);

    private sealed record LearningData(
        List<AnswerFact> Answers,
        List<SessionFact> Sessions,
        List<CategoryFact> Categories,
        Dictionary<int, TopicFact> Topics,
        List<LevelFact> Levels);
}
