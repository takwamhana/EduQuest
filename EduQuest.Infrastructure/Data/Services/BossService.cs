using EduQuest.Application.Interfaces.Repositories;
using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Application.Services;
using EduQuest.Application.Settings;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>
/// Boss battles. A battle is a persisted game session (Mode = Boss) built and answered with the same
/// <see cref="GameEngine"/> as missions. Health, hearts and the outcome are never sent by the client:
/// after each answer the server replays every persisted answer through <see cref="BossRules"/>.
/// </summary>
public class BossService : IBossService
{
    private readonly EduQuestDbContext _context;
    private readonly IGameRepository _games;
    private readonly IQuestionRepository _questions;
    private readonly IRevisionService _revision;
    private readonly IGamificationService _gamification;
    private readonly IProgressionService _progression;
    private readonly GameSettings _gameSettings;

    public BossService(
        EduQuestDbContext context,
        IGameRepository games,
        IQuestionRepository questions,
        IRevisionService revision,
        IGamificationService gamification,
        IProgressionService progression,
        GameSettings gameSettings)
    {
        _context = context;
        _games = games;
        _questions = questions;
        _revision = revision;
        _gamification = gamification;
        _progression = progression;
        _gameSettings = gameSettings;
    }

    /// <summary>Random source; replaceable in tests.</summary>
    public Random Random { get; set; } = Random.Shared;

    public async Task<StartBossResult> StartOrResumeAsync(string playerId, int bossId)
    {
        RequirePlayer(playerId);

        var active = await _context.BossBattles.AsNoTracking()
            .Where(battle => battle.PlayerId == playerId && battle.BossId == bossId && battle.Outcome == BossBattleOutcome.InProgress)
            .OrderByDescending(battle => battle.StartedAt)
            .FirstOrDefaultAsync();
        if (active is not null)
        {
            return new StartBossResult(active.Id, true, null);
        }

        var snapshot = await _progression.GetSnapshotAsync(playerId);
        var boss = snapshot.Boss(bossId);
        if (boss is null)
        {
            return StartBossResult.Failed("This boss does not exist or is not available.");
        }

        if (!boss.Unlocked)
        {
            return StartBossResult.Failed($"The {boss.Name} is still locked. {string.Join(" ", boss.UnmetConditions)}");
        }

        var skills = boss.Skills
            .Select(requirement => snapshot.Skill(requirement.SkillId))
            .OfType<SkillView>()
            .ToList();
        var eligible = await _questions.GetPlayableQuestionIdsForSkillsAsync(skills.Select(skill => (skill.TopicId, skill.LevelId)).ToList());
        var needed = BossRules.QuestionsNeeded(boss.HitsToDefeat, boss.PlayerHearts);
        if (eligible.Count < needed)
        {
            return StartBossResult.Failed($"The {boss.Name} needs at least {needed} questions in its skills, but only {eligible.Count} are available. Please tell your teacher.");
        }

        var recent = await _games.GetRecentlySeenQuestionIdsAsync(playerId, Math.Max(0, _gameSettings.RecentSessionsToAvoid));
        var selectedIds = QuestionSelector.Select(eligible, recent, needed, Random);
        var questions = (await _questions.GetWithOptionsByIdsAsync(selectedIds)).ToDictionary(question => question.Id);
        var selections = GameEngine.BuildSelection(selectedIds, questions, Random);
        var hardest = skills.OrderByDescending(skill => skill.LevelNumber).First();

        var session = await _games.CreateSessionAsync(new GameSession
        {
            PlayerId = playerId,
            Mode = GameMode.Boss,
            CategoryId = boss.CategoryId,
            LevelId = hardest.LevelId,
            TopicId = null,
            StartedAt = DateTime.UtcNow,
            TotalQuestions = selections.Count
        }, selections);

        var battle = new BossBattle
        {
            BossId = boss.Id,
            PlayerId = playerId,
            GameSessionId = session.Id,
            StartedAt = session.StartedAt,
            BossHealth = Math.Max(1, boss.MaxHealth),
            HeartsLeft = Math.Max(1, boss.PlayerHearts),
            Outcome = BossBattleOutcome.InProgress
        };
        _context.BossBattles.Add(battle);
        await _context.SaveChangesAsync();

        return new StartBossResult(battle.Id, false, null);
    }

    public async Task<BossBattleState?> GetBattleAsync(int battleId, string playerId)
    {
        var battle = await LoadOwnedBattleAsync(battleId, playerId);
        if (battle is null)
        {
            return null;
        }

        var session = await _games.GetSessionAsync(battle.GameSessionId);
        if (session is null)
        {
            return null;
        }

        var selections = await _games.GetSelectedQuestionsAsync(session.Id);
        var fight = Replay(battle.Boss, selections, session.Answers);
        var answers = session.Answers.ToDictionary(answer => answer.QuestionId);

        return new BossBattleState
        {
            BattleId = battle.Id,
            SessionId = session.Id,
            Boss = ToView(battle.Boss),
            Fight = fight,
            Questions = selections.Select(GameEngine.ToView).ToList(),
            Answers = selections
                .Where(selection => answers.ContainsKey(selection.QuestionId))
                .ToDictionary(selection => selection.QuestionId, selection => GameEngine.BuildFeedback(selection.Question, answers[selection.QuestionId])),
            Stars = battle.Stars,
            StartedAt = battle.StartedAt,
            CompletedAt = battle.CompletedAt
        };
    }

    public async Task<BossAnswerResult> SubmitAnswerAsync(int battleId, int questionId, int selectedOptionId, string playerId)
    {
        RequirePlayer(playerId);

        var battle = await LoadOwnedBattleAsync(battleId, playerId, tracked: true)
            ?? throw new UnauthorizedAccessException("This battle does not belong to the signed-in student.");

        var session = await _games.GetSessionAsync(battle.GameSessionId)
            ?? throw new InvalidOperationException("This battle has no questions.");
        var selections = await _games.GetSelectedQuestionsAsync(session.Id);
        var selection = selections.FirstOrDefault(item => item.QuestionId == questionId)
            ?? throw new ArgumentException("This question is not part of the battle.");

        // A question answered before (double click, refresh) returns the same result without a new turn.
        var previous = session.Answers.FirstOrDefault(answer => answer.QuestionId == questionId);
        if (previous is not null)
        {
            var current = Replay(battle.Boss, selections, session.Answers);
            return new BossAnswerResult(GameEngine.BuildFeedback(selection.Question, previous),
                current.Turns.FirstOrDefault(turn => turn.QuestionId == questionId), current, null);
        }

        var before = Replay(battle.Boss, selections, session.Answers);
        if (before.IsOver || battle.Outcome != BossBattleOutcome.InProgress)
        {
            throw new InvalidOperationException("This battle is already over.");
        }

        // Questions must be answered in their persisted order: no skipping to an easier one.
        var expected = selections.First(item => session.Answers.All(answer => answer.QuestionId != item.QuestionId));
        if (expected.QuestionId != questionId)
        {
            throw new InvalidOperationException("Answer the current question first.");
        }

        var (answer, _) = await GameEngine.RecordAnswerAsync(_games, _revision, session, selection, selectedOptionId, playerId);
        var answers = session.Answers.Where(item => item.QuestionId != questionId).Append(answer).ToList();
        var fight = Replay(battle.Boss, selections, answers);

        GameEngine.ApplyScore(session, selections, answers);
        battle.BossHealth = fight.BossHealth;
        battle.HeartsLeft = fight.HeartsLeft;

        RewardSummary? rewards = null;
        if (fight.IsOver)
        {
            var now = DateTime.UtcNow;
            battle.Outcome = fight.Outcome;
            battle.Stars = BossRules.Stars(fight);
            battle.CompletedAt = now;
            session.CompletedAt = now;
            session.TotalQuestions = answers.Count;
        }

        await _games.UpdateSessionAsync(session);
        await _context.SaveChangesAsync();

        if (fight.IsOver)
        {
            rewards = await _gamification.OnBossBattleCompletedAsync(playerId, battle.Id);
        }

        return new BossAnswerResult(
            GameEngine.BuildFeedback(selection.Question, answer),
            fight.Turns.FirstOrDefault(turn => turn.QuestionId == questionId),
            fight,
            rewards);
    }

    // ------------------------------------------------------------------------------------------

    private static BossFightState Replay(Boss boss, IReadOnlyList<SessionQuestion> selections, IEnumerable<SessionAnswer> answers)
    {
        var byQuestion = answers.ToDictionary(answer => answer.QuestionId);
        var ordered = selections
            .Where(selection => byQuestion.ContainsKey(selection.QuestionId))
            .Select(selection => (selection.QuestionId, byQuestion[selection.QuestionId].IsCorrect));
        return BossRules.Replay(boss.MaxHealth, boss.HitsToDefeat, boss.PlayerHearts, selections.Count, ordered);
    }

    private async Task<BossBattle?> LoadOwnedBattleAsync(int battleId, string playerId, bool tracked = false)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            return null;
        }

        var query = _context.BossBattles.Include(battle => battle.Boss).ThenInclude(boss => boss.Category).AsQueryable();
        if (!tracked)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(battle => battle.Id == battleId && battle.PlayerId == playerId);
    }

    private static BossView ToView(Boss boss) => new()
    {
        Id = boss.Id,
        Name = boss.Name,
        Description = boss.Description,
        Illustration = boss.Illustration,
        CategoryId = boss.CategoryId,
        WorldName = boss.Category.DisplayWorldName,
        Color = boss.Category.Color,
        MaxHealth = boss.MaxHealth,
        HitsToDefeat = boss.HitsToDefeat,
        PlayerHearts = boss.PlayerHearts,
        XpReward = boss.XpReward,
        RequiredMasteryPercent = boss.RequiredMasteryPercent,
        RequiredPlayerLevel = boss.RequiredPlayerLevel
    };

    private static void RequirePlayer(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("You must be signed in to battle.");
        }
    }
}
