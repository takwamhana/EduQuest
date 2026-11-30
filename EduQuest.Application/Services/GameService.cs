using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

/// <summary>
/// Game engine. Question selection, answer validation, scoring and completion all happen here,
/// server-side; the UI only sends ids and never receives which option is correct before answering.
/// </summary>
public class GameService : IGameService
{
    private readonly IGameRepository _gameRepository;
    private readonly IQuestionRepository _questionRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly ILevelRepository _levelRepository;
    private readonly ITopicRepository _topicRepository;
    private readonly IRevisionService _revisionService;
    private readonly IGamificationService _gamificationService;
    private readonly GameSettings _gameSettings;
    private readonly LearningSettings _learningSettings;

    public GameService(
        IGameRepository gameRepository,
        IQuestionRepository questionRepository,
        ICategoryRepository categoryRepository,
        ILevelRepository levelRepository,
        ITopicRepository topicRepository,
        IRevisionService revisionService,
        IGamificationService gamificationService,
        GameSettings gameSettings,
        LearningSettings learningSettings)
    {
        _gameRepository = gameRepository;
        _questionRepository = questionRepository;
        _categoryRepository = categoryRepository;
        _levelRepository = levelRepository;
        _topicRepository = topicRepository;
        _revisionService = revisionService;
        _gamificationService = gamificationService;
        _gameSettings = gameSettings;
        _learningSettings = learningSettings;
    }

    /// <summary>Random source; replaceable in tests.</summary>
    public Random Random { get; set; } = Random.Shared;

    public async Task<StartGameResult> StartOrResumeAsync(string playerId, int categoryId, int levelId, int? topicId, bool forceNew = false)
    {
        RequirePlayer(playerId);

        var category = await _categoryRepository.GetByIdAsync(categoryId);
        if (category is null || !category.IsActive)
        {
            return StartGameResult.Failed("This category does not exist or is no longer available.");
        }

        var level = await _levelRepository.GetByIdAsync(levelId);
        if (level is null)
        {
            return StartGameResult.Failed("This level does not exist.");
        }

        if (topicId.HasValue)
        {
            var topic = await _topicRepository.GetByIdAsync(topicId.Value);
            if (topic is null || topic.CategoryId != categoryId || !topic.IsActive)
            {
                return StartGameResult.Failed("This topic does not exist or is no longer available.");
            }
        }

        if (!forceNew)
        {
            var resumable = await _gameRepository.FindResumableSessionAsync(
                playerId, categoryId, levelId, topicId,
                DateTime.UtcNow.AddHours(-Math.Max(1, _gameSettings.ResumeWindowHours)));

            if (resumable is not null)
            {
                return new StartGameResult(resumable.Id, true, null);
            }
        }

        var eligible = await _questionRepository.GetPlayableQuestionIdsAsync(categoryId, levelId, topicId);
        if (eligible.Count == 0)
        {
            return StartGameResult.Failed("There are no questions available for this selection yet. Try another level or topic.");
        }

        var recent = await _gameRepository.GetRecentlySeenQuestionIdsAsync(
            playerId, categoryId, levelId, Math.Max(0, _gameSettings.RecentSessionsToAvoid));

        var selectedIds = QuestionSelector.Select(eligible, recent, Math.Max(1, _gameSettings.QuestionsPerSession), Random);
        var questions = (await _questionRepository.GetWithOptionsByIdsAsync(selectedIds)).ToDictionary(q => q.Id);

        var selections = selectedIds
            .Where(questions.ContainsKey)
            .Select((id, index) => new SessionQuestion
            {
                QuestionId = id,
                QuestionOrder = index,
                OptionOrder = QuestionSelector.SerializeOrder(
                    QuestionSelector.Shuffle(questions[id].Options.Select(option => option.Id), Random))
            })
            .ToList();

        var session = await _gameRepository.CreateSessionAsync(new GameSession
        {
            PlayerId = playerId,
            CategoryId = categoryId,
            LevelId = levelId,
            TopicId = topicId,
            StartedAt = DateTime.UtcNow,
            TotalQuestions = selections.Count
        }, selections);

        return new StartGameResult(session.Id, false, null);
    }

    public async Task<GameState?> GetGameStateAsync(int sessionId, string playerId)
    {
        var session = await GetOwnedSessionAsync(sessionId, playerId);
        if (session is null)
        {
            return null;
        }

        var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
        var answers = session.Answers.ToDictionary(answer => answer.QuestionId);

        return new GameState
        {
            SessionId = session.Id,
            CategoryId = session.CategoryId,
            CategoryName = session.Category.Name,
            CategoryIcon = session.Category.Icon,
            LevelId = session.LevelId,
            LevelName = session.Level.Name,
            TopicId = session.TopicId,
            TopicName = session.Topic?.Name,
            IsCompleted = session.CompletedAt.HasValue,
            Score = session.Score,
            Questions = selections.Select(ToView).ToList(),
            Answers = selections
                .Where(selection => answers.ContainsKey(selection.QuestionId))
                .ToDictionary(
                    selection => selection.QuestionId,
                    selection => BuildFeedback(selection.Question, answers[selection.QuestionId]))
        };
    }

    public async Task<AnswerFeedback> SubmitAnswerAsync(int sessionId, int questionId, int selectedOptionId, string playerId)
    {
        RequirePlayer(playerId);

        var session = await GetOwnedSessionAsync(sessionId, playerId)
            ?? throw new UnauthorizedAccessException("This game does not belong to the signed-in student.");

        if (session.CompletedAt.HasValue)
        {
            throw new InvalidOperationException("This game is already finished.");
        }

        var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
        var selection = selections.FirstOrDefault(item => item.QuestionId == questionId)
            ?? throw new ArgumentException("This question is not part of the current game.");

        var question = selection.Question;
        var existing = session.Answers.FirstOrDefault(answer => answer.QuestionId == questionId);
        if (existing is not null)
        {
            return BuildFeedback(question, existing);
        }

        var option = question.Options.FirstOrDefault(item => item.Id == selectedOptionId)
            ?? throw new ArgumentException("Invalid answer option.");

        var answer = new SessionAnswer
        {
            GameSessionId = sessionId,
            QuestionId = questionId,
            SelectedOptionId = option.Id,
            IsCorrect = option.IsCorrect,
            AnsweredAt = DateTime.UtcNow
        };

        if (!await _gameRepository.TryAddAnswerAsync(answer))
        {
            // A concurrent submission (double click, second tab) already stored an answer.
            var stored = (await _gameRepository.GetSessionAsync(sessionId))?.Answers
                .FirstOrDefault(item => item.QuestionId == questionId);
            return stored is null
                ? throw new InvalidOperationException("The answer could not be saved. Please try again.")
                : BuildFeedback(question, stored);
        }

        await _revisionService.RecordGameAttemptAsync(playerId, questionId, answer.IsCorrect);

        var answered = session.Answers
            .Where(item => item.QuestionId != questionId)
            .Append(answer)
            .ToList();
        ApplyScore(session, selections, answered);
        await _gameRepository.UpdateSessionAsync(session);

        return BuildFeedback(question, answer);
    }

    public async Task<RewardSummary> CompleteSessionAsync(int sessionId, string playerId)
    {
        RequirePlayer(playerId);

        var session = await GetOwnedSessionAsync(sessionId, playerId)
            ?? throw new UnauthorizedAccessException("This game does not belong to the signed-in student.");

        if (!session.CompletedAt.HasValue)
        {
            var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
            var answeredIds = session.Answers.Select(answer => answer.QuestionId).ToHashSet();

            if (selections.Count == 0 || selections.Any(selection => !answeredIds.Contains(selection.QuestionId)))
            {
                throw new InvalidOperationException("Answer every question before finishing the game.");
            }

            ApplyScore(session, selections, session.Answers.ToList());
            session.TotalQuestions = selections.Count;
            session.CompletedAt = DateTime.UtcNow;
            await _gameRepository.UpdateSessionAsync(session);
        }

        // Idempotent: the XP ledger guarantees a session is only rewarded once.
        return await _gamificationService.OnGameCompletedAsync(playerId, sessionId);
    }

    public async Task<GameResultView?> GetResultAsync(int sessionId, string playerId)
    {
        var session = await GetOwnedSessionAsync(sessionId, playerId);
        if (session is null || !session.CompletedAt.HasValue)
        {
            return null;
        }

        var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
        var answers = session.Answers.ToDictionary(answer => answer.QuestionId);
        var percent = AdaptiveRules.Percent(session.CorrectAnswers, session.TotalQuestions);
        var band = AdaptiveRules.Classify(percent, _learningSettings);
        var harder = await _levelRepository.GetNextHarderAsync(session.Level.LevelNumber);
        var previousBest = await _gameRepository.GetBestPreviousPercentAsync(playerId, session.CategoryId, session.LevelId, session.Id);

        var reviewed = selections.Select(selection =>
        {
            answers.TryGetValue(selection.QuestionId, out var answer);
            var correct = selection.Question.Options.FirstOrDefault(option => option.IsCorrect);
            var selected = answer is null ? null : selection.Question.Options.FirstOrDefault(option => option.Id == answer.SelectedOptionId);
            return new ReviewedAnswer(
                selection.QuestionOrder + 1,
                selection.Question.Text,
                selection.Question.Topic?.Name,
                selected?.Text,
                correct?.Text ?? string.Empty,
                answer?.IsCorrect ?? false,
                selection.Question.Explanation);
        }).ToList();

        // Weakest topic of this game: the topic with the lowest success rate among topics with a mistake.
        var weakest = selections
            .Where(selection => selection.Question.TopicId.HasValue)
            .GroupBy(selection => (selection.Question.TopicId!.Value, selection.Question.Topic!.Name))
            .Select(group => new
            {
                group.Key.Value,
                group.Key.Name,
                Total = group.Count(),
                Correct = group.Count(selection => answers.TryGetValue(selection.QuestionId, out var a) && a.IsCorrect)
            })
            .Where(topic => topic.Correct < topic.Total)
            .OrderBy(topic => topic.Correct / (double)topic.Total)
            .ThenByDescending(topic => topic.Total)
            .FirstOrDefault();

        return new GameResultView
        {
            SessionId = session.Id,
            CategoryId = session.CategoryId,
            CategoryName = session.Category.Name,
            CategoryIcon = session.Category.Icon,
            LevelId = session.LevelId,
            LevelName = session.Level.Name,
            TopicId = session.TopicId,
            TopicName = session.Topic?.Name,
            Score = session.Score,
            CorrectAnswers = session.CorrectAnswers,
            TotalQuestions = session.TotalQuestions,
            SuccessPercent = percent,
            PreviousBestPercent = previousBest,
            Duration = session.CompletedAt - session.StartedAt,
            XpEarned = await _gamificationService.GetXpForSessionAsync(playerId, session.Id),
            Advice = AdaptiveRules.GameAdvice(band, harder is not null),
            HarderLevelId = band == PerformanceBand.Excellent ? harder?.Id : null,
            HarderLevelName = band == PerformanceBand.Excellent ? harder?.Name : null,
            WeakestTopicId = band is PerformanceBand.NeedsPractice or PerformanceBand.NeedsReview ? weakest?.Value : null,
            WeakestTopicName = band is PerformanceBand.NeedsPractice or PerformanceBand.NeedsReview ? weakest?.Name : null,
            Answers = reviewed
        };
    }

    public async Task<IReadOnlyList<GameHistoryItem>> GetHistoryAsync(string playerId, int take = 50)
    {
        RequirePlayer(playerId);
        var sessions = await _gameRepository.GetHistoryAsync(playerId, Math.Clamp(take, 1, 200));
        return sessions.Select(session => new GameHistoryItem(
            session.Id,
            session.Category.Name,
            session.Category.Icon,
            session.Level.Name,
            session.Topic?.Name,
            session.Score,
            session.CorrectAnswers,
            session.TotalQuestions,
            AdaptiveRules.Percent(session.CorrectAnswers, session.TotalQuestions),
            session.StartedAt,
            session.CompletedAt)).ToList();
    }

    private async Task<GameSession?> GetOwnedSessionAsync(int sessionId, string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            return null;
        }

        var session = await _gameRepository.GetSessionAsync(sessionId);
        return session is not null && session.PlayerId == playerId ? session : null;
    }

    private static void ApplyScore(GameSession session, IReadOnlyList<SessionQuestion> selections, IReadOnlyCollection<SessionAnswer> answers)
    {
        var points = selections.ToDictionary(selection => selection.QuestionId, selection => selection.Question.Points);
        var correct = answers.Where(answer => answer.IsCorrect).ToList();
        session.CorrectAnswers = correct.Count;
        session.Score = correct.Sum(answer => points.TryGetValue(answer.QuestionId, out var value) ? value : 0);
    }

    private static GameQuestionView ToView(SessionQuestion selection)
    {
        var question = selection.Question;
        var order = QuestionSelector.ParseOrder(selection.OptionOrder);
        var byId = question.Options.ToDictionary(option => option.Id);

        // Persisted order first; options added after the session started (or legacy sessions) follow by id.
        var ordered = order.Where(byId.ContainsKey).Select(id => byId[id])
            .Concat(question.Options.Where(option => !order.Contains(option.Id)).OrderBy(option => option.Id))
            .Select(option => new GameOptionView(option.Id, option.Text))
            .ToList();

        return new GameQuestionView(question.Id, question.Text, question.ImageUrl, question.Points, question.Topic?.Name, ordered);
    }

    private static AnswerFeedback BuildFeedback(Question question, SessionAnswer answer)
    {
        var correct = question.Options.FirstOrDefault(option => option.IsCorrect);
        return new AnswerFeedback(
            question.Id,
            answer.SelectedOptionId,
            answer.IsCorrect,
            correct?.Id ?? 0,
            correct?.Text ?? string.Empty,
            question.Explanation,
            answer.IsCorrect ? question.Points : 0);
    }

    private static void RequirePlayer(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("You must be signed in to play.");
        }
    }
}
