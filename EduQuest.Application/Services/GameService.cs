using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;

namespace EduQuest.Application.Services;

/// <summary>
/// Game engine for missions. Question selection, unlock checks, answer validation, scoring and
/// completion all happen here, server-side; the UI only sends ids and never receives which option is
/// correct before answering. Boss battles reuse the same mechanics through <see cref="GameEngine"/>.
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
    private readonly IProgressionService _progressionService;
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
        IProgressionService progressionService,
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
        _progressionService = progressionService;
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

        IReadOnlyCollection<int>? allowedTopics = null;
        if (topicId.HasValue)
        {
            var topic = await _topicRepository.GetByIdAsync(topicId.Value);
            if (topic is null || topic.CategoryId != categoryId || !topic.IsActive)
            {
                return StartGameResult.Failed("This topic does not exist or is no longer available.");
            }

            // Locked zones and skills cannot be played, whatever URL is used.
            if (await _progressionService.GetMissionLockReasonAsync(playerId, topic.Id, levelId) is { } reason)
            {
                return StartGameResult.Failed(reason);
            }
        }
        else
        {
            // A mixed game only draws questions from the zones and skills the player has unlocked.
            allowedTopics = await _progressionService.GetPlayableTopicIdsAsync(playerId, categoryId, levelId);
            if (allowedTopics.Count == 0)
            {
                return StartGameResult.Failed("You haven't unlocked any zone of this world at this level yet. Start with an available zone on the map.");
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

        var eligible = await _questionRepository.GetPlayableQuestionIdsAsync(categoryId, levelId, topicId, allowedTopics);
        if (eligible.Count == 0)
        {
            return StartGameResult.Failed("There are no questions available for this selection yet. Try another level or topic.");
        }

        var recent = await _gameRepository.GetRecentlySeenQuestionIdsAsync(
            playerId, categoryId, levelId, Math.Max(0, _gameSettings.RecentSessionsToAvoid));

        var selectedIds = QuestionSelector.Select(eligible, recent, Math.Max(1, _gameSettings.QuestionsPerSession), Random);
        var questions = (await _questionRepository.GetWithOptionsByIdsAsync(selectedIds)).ToDictionary(q => q.Id);
        var selections = GameEngine.BuildSelection(selectedIds, questions, Random);

        var session = await _gameRepository.CreateSessionAsync(new GameSession
        {
            PlayerId = playerId,
            Mode = GameMode.Mission,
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
        if (session is null || session.Mode != GameMode.Mission)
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
            ZoneName = session.Topic?.DisplayZoneName,
            IsCompleted = session.CompletedAt.HasValue,
            Score = session.Score,
            HintsRemaining = Math.Max(0, _gameSettings.HintsPerMission - selections.Count(selection => selection.HintRemovedOptionId.HasValue)),
            Questions = selections.Select(GameEngine.ToView).ToList(),
            Answers = selections
                .Where(selection => answers.ContainsKey(selection.QuestionId))
                .ToDictionary(
                    selection => selection.QuestionId,
                    selection => GameEngine.BuildFeedback(selection.Question, answers[selection.QuestionId]))
        };
    }

    public async Task<AnswerFeedback> SubmitAnswerAsync(int sessionId, int questionId, int selectedOptionId, string playerId)
    {
        RequirePlayer(playerId);

        var session = await GetOwnedSessionAsync(sessionId, playerId)
            ?? throw new UnauthorizedAccessException("This game does not belong to the signed-in student.");

        if (session.Mode != GameMode.Mission)
        {
            throw new InvalidOperationException("Boss battles are answered from the battle screen.");
        }

        if (session.CompletedAt.HasValue)
        {
            throw new InvalidOperationException("This game is already finished.");
        }

        var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
        var selection = selections.FirstOrDefault(item => item.QuestionId == questionId)
            ?? throw new ArgumentException("This question is not part of the current game.");

        var (answer, isNew) = await GameEngine.RecordAnswerAsync(_gameRepository, _revisionService, session, selection, selectedOptionId, playerId);
        if (isNew)
        {
            var answered = session.Answers
                .Where(item => item.QuestionId != questionId)
                .Append(answer)
                .ToList();
            GameEngine.ApplyScore(session, selections, answered);
            await _gameRepository.UpdateSessionAsync(session);
        }

        return GameEngine.BuildFeedback(selection.Question, answer);
    }

    public async Task<GameQuestionView> UseHintAsync(int sessionId, int questionId, string playerId)
    {
        RequirePlayer(playerId);

        var session = await GetOwnedSessionAsync(sessionId, playerId)
            ?? throw new UnauthorizedAccessException("This game does not belong to the signed-in student.");

        if (session.Mode != GameMode.Mission || session.CompletedAt.HasValue)
        {
            throw new InvalidOperationException("Hints are only available during a mission.");
        }

        var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
        var selection = selections.FirstOrDefault(item => item.QuestionId == questionId)
            ?? throw new ArgumentException("This question is not part of the current game.");

        if (selection.HintRemovedOptionId.HasValue)
        {
            return GameEngine.ToView(selection); // Already hinted: idempotent.
        }

        if (session.Answers.Any(answer => answer.QuestionId == questionId))
        {
            throw new InvalidOperationException("This question has already been answered.");
        }

        if (!session.Answers.Any(answer => !answer.IsCorrect))
        {
            throw new InvalidOperationException("The fox gives hints once a mission gets difficult — after your first mistake.");
        }

        if (selections.Count(item => item.HintRemovedOptionId.HasValue) >= _gameSettings.HintsPerMission)
        {
            throw new InvalidOperationException("You have used every hint of this mission.");
        }

        var wrongOptions = selection.Question.Options.Where(option => !option.IsCorrect).ToList();
        if (selection.Question.Options.Count < 3 || wrongOptions.Count == 0)
        {
            throw new InvalidOperationException("This question is too short for a hint.");
        }

        var removed = wrongOptions[Random.Next(wrongOptions.Count)];
        if (await _gameRepository.TrySetHintAsync(selection.Id, removed.Id))
        {
            selection.HintRemovedOptionId = removed.Id;
        }
        else
        {
            // A concurrent request stored a hint first: return the persisted one.
            selection = (await _gameRepository.GetSelectedQuestionsAsync(sessionId)).First(item => item.QuestionId == questionId);
        }

        return GameEngine.ToView(selection);
    }

    public async Task<RewardSummary> CompleteSessionAsync(int sessionId, string playerId)
    {
        RequirePlayer(playerId);

        var session = await GetOwnedSessionAsync(sessionId, playerId)
            ?? throw new UnauthorizedAccessException("This game does not belong to the signed-in student.");

        if (session.Mode != GameMode.Mission)
        {
            throw new InvalidOperationException("Boss battles end automatically.");
        }

        if (!session.CompletedAt.HasValue)
        {
            var selections = await _gameRepository.GetSelectedQuestionsAsync(sessionId);
            var answeredIds = session.Answers.Select(answer => answer.QuestionId).ToHashSet();

            if (selections.Count == 0 || selections.Any(selection => !answeredIds.Contains(selection.QuestionId)))
            {
                throw new InvalidOperationException("Answer every question before finishing the game.");
            }

            GameEngine.ApplyScore(session, selections, session.Answers.ToList());
            session.TotalQuestions = selections.Count;
            session.CompletedAt = DateTime.UtcNow;
            await _gameRepository.UpdateSessionAsync(session);
        }

        // Idempotent: the XP ledger and the reward log guarantee a session is only rewarded once.
        return await _gamificationService.OnGameCompletedAsync(playerId, sessionId);
    }

    public async Task<GameResultView?> GetResultAsync(int sessionId, string playerId)
    {
        var session = await GetOwnedSessionAsync(sessionId, playerId);
        if (session is null || !session.CompletedAt.HasValue || session.Mode != GameMode.Mission)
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

        // A harder level is only suggested when the player has unlocked it for this zone.
        var harderUnlocked = harder is not null
            && (session.TopicId is not { } topicId
                || await _progressionService.GetMissionLockReasonAsync(playerId, topicId, harder.Id) is null);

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
            ZoneName = session.Topic?.DisplayZoneName,
            Score = session.Score,
            CorrectAnswers = session.CorrectAnswers,
            TotalQuestions = session.TotalQuestions,
            SuccessPercent = percent,
            Stars = StarRules.ForPercent(percent, _learningSettings),
            PreviousBestPercent = previousBest,
            Duration = session.CompletedAt - session.StartedAt,
            XpEarned = await _gamificationService.GetXpForSessionAsync(playerId, session.Id),
            Advice = AdaptiveRules.GameAdvice(band, harder is not null && harderUnlocked),
            HarderLevelId = band == PerformanceBand.Excellent && harderUnlocked ? harder?.Id : null,
            HarderLevelName = band == PerformanceBand.Excellent && harderUnlocked ? harder?.Name : null,
            WeakestTopicId = band is PerformanceBand.NeedsPractice or PerformanceBand.NeedsReview ? weakest?.Value : null,
            WeakestTopicName = band is PerformanceBand.NeedsPractice or PerformanceBand.NeedsReview ? weakest?.Name : null,
            Answers = reviewed
        };
    }

    public async Task<IReadOnlyList<GameHistoryItem>> GetHistoryAsync(string playerId, int take = 50)
    {
        RequirePlayer(playerId);
        var sessions = await _gameRepository.GetHistoryAsync(playerId, Math.Clamp(take, 1, 200));
        var battles = await _gameRepository.GetBossBattleIdsAsync(sessions.Where(session => session.Mode == GameMode.Boss).Select(session => session.Id).ToList());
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
            session.CompletedAt,
            session.Mode == GameMode.Boss,
            battles.TryGetValue(session.Id, out var battleId) ? battleId : null)).ToList();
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

    private static void RequirePlayer(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("You must be signed in to play.");
        }
    }
}
