using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

public class RevisionService : IRevisionService
{
    private const int AttemptsShownPerQuestion = 10;

    private readonly EduQuestDbContext _context;
    private readonly IGamificationService _gamificationService;

    public RevisionService(EduQuestDbContext context, IGamificationService gamificationService)
    {
        _context = context;
        _gamificationService = gamificationService;
    }

    public async Task RecordGameAttemptAsync(string playerId, int questionId, bool isCorrect)
    {
        var now = DateTime.UtcNow;
        var review = await _context.QuestionReviews
            .FirstOrDefaultAsync(r => r.PlayerId == playerId && r.QuestionId == questionId);

        if (review is null)
        {
            if (isCorrect)
            {
                return; // Only mistakes enter the revision schedule.
            }

            _context.QuestionReviews.Add(SpacedRepetition.CreateAfterMistake(playerId, questionId, now));
        }
        else
        {
            SpacedRepetition.Apply(review, isCorrect, now);
        }

        await _context.SaveChangesAsync();
    }

    public async Task<RevisionRoomView> GetRevisionRoomAsync(string playerId)
    {
        var now = DateTime.UtcNow;
        var reviews = await _context.QuestionReviews
            .AsNoTracking()
            .Where(review => review.PlayerId == playerId)
            .Include(review => review.Question).ThenInclude(question => question.Options)
            .Include(review => review.Question).ThenInclude(question => question.Topic)
            .Include(review => review.Question).ThenInclude(question => question.Category)
            .Include(review => review.Question).ThenInclude(question => question.Level)
            .AsSplitQuery()
            .ToListAsync();

        var questionIds = reviews.Select(review => review.QuestionId).ToList();

        var gameAttempts = await _context.SessionAnswers
            .AsNoTracking()
            .Where(answer => answer.GameSession.PlayerId == playerId && questionIds.Contains(answer.QuestionId))
            .Select(answer => new { answer.QuestionId, When = answer.AnsweredAt, answer.SelectedOptionId, answer.IsCorrect, Source = "Game" })
            .ToListAsync();

        var revisionAttempts = await _context.RevisionAttempts
            .AsNoTracking()
            .Where(attempt => attempt.PlayerId == playerId && questionIds.Contains(attempt.QuestionId))
            .Select(attempt => new { attempt.QuestionId, When = attempt.AttemptedAt, attempt.SelectedOptionId, attempt.IsCorrect, Source = "Revision" })
            .ToListAsync();

        var attemptsByQuestion = gameAttempts.Concat(revisionAttempts)
            .GroupBy(attempt => attempt.QuestionId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(attempt => attempt.When).ToList());

        var items = reviews
            .Select(review =>
            {
                var question = review.Question;
                var optionText = question.Options.ToDictionary(option => option.Id, option => option.Text);
                attemptsByQuestion.TryGetValue(review.QuestionId, out var attempts);
                return new RevisionItem
                {
                    ReviewId = review.Id,
                    QuestionId = review.QuestionId,
                    QuestionText = question.Text,
                    CategoryName = question.Category.Name,
                    TopicName = question.Topic?.Name,
                    LevelName = question.Level.Name,
                    CorrectOptionText = question.Options.FirstOrDefault(option => option.IsCorrect)?.Text ?? string.Empty,
                    Explanation = question.Explanation,
                    MistakeCount = review.MistakeCount,
                    ConsecutiveCorrect = review.ConsecutiveCorrectAnswers,
                    IntervalDays = review.ReviewIntervalDays,
                    NextReviewDate = review.NextReviewDate,
                    LastAttemptAt = review.LastAttemptAt,
                    IsMastered = review.IsMastered,
                    IsDue = SpacedRepetition.IsDue(review, now),
                    Status = SpacedRepetition.Status(review, now),
                    Attempts = (attempts ?? new())
                        .Take(AttemptsShownPerQuestion)
                        .Select(attempt => new RevisionAttemptView(
                            attempt.When,
                            optionText.TryGetValue(attempt.SelectedOptionId, out var text) ? text : null,
                            attempt.IsCorrect,
                            attempt.Source))
                        .ToList()
                };
            })
            .OrderBy(item => item.IsMastered)
            .ThenByDescending(item => item.IsDue)
            .ThenBy(item => item.NextReviewDate)
            .ToList();

        var topics = reviews
            .Where(review => review.Question.Topic is not null)
            .GroupBy(review => (review.Question.Topic!.Name, review.Question.Category.Name))
            .Select(group => new TopicMistakes(
                group.Key.Item1,
                group.Key.Item2,
                group.Sum(review => review.MistakeCount),
                group.Count(review => !review.IsMastered)))
            .Where(topic => topic.OpenReviews > 0)
            .OrderByDescending(topic => topic.Mistakes)
            .Take(5)
            .ToList();

        return new RevisionRoomView
        {
            DueCount = items.Count(item => item.IsDue),
            ScheduledCount = items.Count(item => !item.IsDue && !item.IsMastered),
            MasteredCount = items.Count(item => item.IsMastered),
            Items = items,
            TopicsNeedingAttention = topics
        };
    }

    public async Task<RevisionPracticeQuestion?> GetNextDueQuestionAsync(string playerId, IReadOnlyCollection<int>? skipReviewIds = null)
    {
        var now = DateTime.UtcNow;
        var skip = (skipReviewIds ?? Array.Empty<int>()).ToArray();

        var dueQuery = _context.QuestionReviews
            .AsNoTracking()
            .Where(review => review.PlayerId == playerId
                             && !review.IsMastered
                             && review.NextReviewDate <= now
                             && review.Question.IsActive
                             && !skip.Contains(review.Id));

        var remaining = await dueQuery.CountAsync();
        var next = await dueQuery.OrderBy(review => review.NextReviewDate).Select(review => review.Id).FirstOrDefaultAsync();
        return next == 0 ? null : await BuildPracticeAsync(playerId, next, remaining);
    }

    public async Task<RevisionPracticeQuestion?> GetPracticeQuestionAsync(string playerId, int reviewId)
    {
        var due = await CountDueAsync(playerId);
        return await BuildPracticeAsync(playerId, reviewId, due);
    }

    public async Task<RevisionAnswerResult> SubmitRevisionAnswerAsync(string playerId, int reviewId, int selectedOptionId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("You must be signed in to revise.");
        }

        var review = await _context.QuestionReviews
            .Include(item => item.Question).ThenInclude(question => question.Options)
            .FirstOrDefaultAsync(item => item.Id == reviewId && item.PlayerId == playerId)
            ?? throw new UnauthorizedAccessException("This revision item does not belong to the signed-in student.");

        var question = review.Question;
        var option = question.Options.FirstOrDefault(item => item.Id == selectedOptionId)
            ?? throw new ArgumentException("Invalid answer option.");

        var now = DateTime.UtcNow;
        var wasDue = SpacedRepetition.IsDue(review, now);
        SpacedRepetition.Apply(review, option.IsCorrect, now);

        var attempt = new RevisionAttempt
        {
            PlayerId = playerId,
            QuestionId = question.Id,
            SelectedOptionId = option.Id,
            IsCorrect = option.IsCorrect,
            WasDue = wasDue,
            AttemptedAt = now
        };
        _context.RevisionAttempts.Add(attempt);
        await _context.SaveChangesAsync();

        var rewards = await _gamificationService.OnRevisionAnsweredAsync(playerId, attempt.Id, option.IsCorrect, wasDue);
        var correct = question.Options.First(item => item.IsCorrect);

        return new RevisionAnswerResult(
            new AnswerFeedback(question.Id, option.Id, option.IsCorrect, correct.Id, correct.Text, question.Explanation, 0),
            review.IsMastered,
            review.NextReviewDate,
            rewards.XpGained);
    }

    public Task<int> CountDueAsync(string playerId)
    {
        var now = DateTime.UtcNow;
        return _context.QuestionReviews.CountAsync(review => review.PlayerId == playerId
                                                             && !review.IsMastered
                                                             && review.NextReviewDate <= now
                                                             && review.Question.IsActive);
    }

    private async Task<RevisionPracticeQuestion?> BuildPracticeAsync(string playerId, int reviewId, int remaining)
    {
        var review = await _context.QuestionReviews
            .AsNoTracking()
            .Include(item => item.Question).ThenInclude(question => question.Options)
            .Include(item => item.Question).ThenInclude(question => question.Topic)
            .Include(item => item.Question).ThenInclude(question => question.Category)
            .Include(item => item.Question).ThenInclude(question => question.Level)
            .AsSplitQuery()
            .FirstOrDefaultAsync(item => item.Id == reviewId && item.PlayerId == playerId);

        if (review is null || review.Question.Options.Count(option => option.IsCorrect) != 1)
        {
            return null;
        }

        var question = review.Question;
        var options = QuestionSelector.Shuffle(question.Options, Random.Shared)
            .Select(option => new GameOptionView(option.Id, option.Text))
            .ToList();

        return new RevisionPracticeQuestion(
            review.Id,
            remaining,
            question.Category.Name,
            question.Topic?.Name,
            question.Level.Name,
            new GameQuestionView(question.Id, question.Text, question.ImageUrl, question.Points, question.Topic?.Name, options));
    }
}
