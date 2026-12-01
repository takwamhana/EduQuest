using EduQuest.Application.Interfaces.Services;
using EduQuest.Application.Models;
using EduQuest.Application.Rules;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>
/// XP, streaks, daily quests and badges. All rewards are written to the XP ledger with a unique
/// source key, so they are granted at most once and can be audited.
/// </summary>
public class GamificationService : IGamificationService
{
    private readonly EduQuestDbContext _context;
    private readonly IProgressionService _progression;

    public GamificationService(EduQuestDbContext context, IProgressionService progression)
    {
        _context = context;
        _progression = progression;
    }

    public async Task<RewardSummary> OnBossBattleCompletedAsync(string playerId, int battleId)
    {
        var progress = await GetOrCreateProgressAsync(playerId);
        var summary = new RewardSummary { LevelBefore = XpRules.LevelForXp(progress.XpPoints) };

        var battle = await _context.BossBattles.AsNoTracking()
            .Include(item => item.Boss)
            .FirstOrDefaultAsync(item => item.Id == battleId && item.PlayerId == playerId);

        if (battle is null || battle.Outcome == BossBattleOutcome.InProgress)
        {
            summary.LevelAfter = summary.LevelBefore;
            return summary;
        }

        // The first victory against a boss is recorded and rewarded once; later victories only improve the stars.
        if (battle.Outcome == BossBattleOutcome.Victory
            && await RewardLedger.AddRewardAsync(_context, playerId, RewardKind.BossDefeated, battle.BossId, $"Defeated the {battle.Boss.Name}"))
        {
            summary.DefeatedBoss = battle.Boss.Name;
            await AddLedgerAsync(playerId, $"boss:{battle.BossId}", battle.Boss.XpReward, $"Boss defeated: {battle.Boss.Name}", summary);
        }

        await FinishActivityAsync(playerId, progress, summary);
        return summary;
    }

    public async Task<RewardSummary> SyncProgressAsync(string playerId)
    {
        var progress = await GetOrCreateProgressAsync(playerId);
        var summary = new RewardSummary { LevelBefore = XpRules.LevelForXp(progress.XpPoints) };
        await ApplyProgressionAsync(playerId, progress, summary);
        return summary;
    }

    public async Task<RewardSummary> OnGameCompletedAsync(string playerId, int sessionId)
    {
        var progress = await GetOrCreateProgressAsync(playerId);
        var summary = new RewardSummary { LevelBefore = XpRules.LevelForXp(progress.XpPoints) };

        var session = await _context.GameSessions
            .AsNoTracking()
            .Include(item => item.Level)
            .Include(item => item.Answers)
            .FirstOrDefaultAsync(item => item.Id == sessionId && item.PlayerId == playerId);

        if (session?.CompletedAt is null)
        {
            summary.LevelAfter = summary.LevelBefore;
            return summary;
        }

        var gameKey = $"game:{sessionId}";
        if (!await LedgerHasAsync(playerId, gameKey))
        {
            var now = DateTime.UtcNow;
            var today = now.Date;

            var completedToday = await _context.GameSessions.CountAsync(item =>
                item.PlayerId == playerId && item.Id != sessionId && item.CompletedAt >= today);
            var completionXp = completedToday < XpRules.DailyCompletionBonusLimit ? XpRules.GameCompleted : 0;

            // Correct answers already rewarded in the last 24 hours (replaying the same game) earn nothing.
            var correctIds = session.Answers.Where(answer => answer.IsCorrect).Select(answer => answer.QuestionId).ToList();
            var since = now - XpRules.RepeatCorrectAnswerWindow;
            var recentlyRewarded = await _context.SessionAnswers
                .Where(answer => answer.GameSession.PlayerId == playerId
                                 && answer.GameSessionId != sessionId
                                 && answer.IsCorrect
                                 && answer.AnsweredAt >= since
                                 && correctIds.Contains(answer.QuestionId))
                .Select(answer => answer.QuestionId)
                .Distinct()
                .ToListAsync();

            var rewardedCorrect = correctIds.Except(recentlyRewarded).Count();
            var answerXp = rewardedCorrect * XpRules.CorrectAnswerPerLevel * Math.Max(1, session.Level.LevelNumber);

            await AddLedgerAsync(playerId, gameKey, completionXp + answerXp,
                $"Completed a {session.Level.Name} game ({session.CorrectAnswers}/{session.TotalQuestions} correct)", summary);

            if (session.TotalQuestions > 0 && session.CorrectAnswers == session.TotalQuestions)
            {
                await AddLedgerAsync(playerId, $"perfect:{sessionId}", XpRules.PerfectScoreBonus, "Perfect score bonus", summary);
            }

            var previousBest = await _context.GameSessions
                .Where(item => item.PlayerId == playerId
                               && item.CategoryId == session.CategoryId
                               && item.LevelId == session.LevelId
                               && item.Id != sessionId
                               && item.CompletedAt != null
                               && item.CompletedAt < session.CompletedAt
                               && item.TotalQuestions > 0)
                .Select(item => (double?)item.CorrectAnswers * 100.0 / item.TotalQuestions)
                .MaxAsync();

            var percent = AdaptiveRules.Percent(session.CorrectAnswers, session.TotalQuestions);
            if (previousBest.HasValue && percent > Math.Round(previousBest.Value))
            {
                await AddLedgerAsync(playerId, $"improve:{sessionId}", XpRules.ImprovementBonus, "Beat your previous best score", summary);
            }
        }

        await FinishActivityAsync(playerId, progress, summary);
        return summary;
    }

    public async Task<RewardSummary> OnRevisionAnsweredAsync(string playerId, int revisionAttemptId, bool isCorrect, bool wasDue)
    {
        var progress = await GetOrCreateProgressAsync(playerId);
        var summary = new RewardSummary { LevelBefore = XpRules.LevelForXp(progress.XpPoints) };

        if (isCorrect && wasDue)
        {
            await AddLedgerAsync(playerId, $"revision:{revisionAttemptId}", XpRules.RevisionCorrect, "Revised a question correctly", summary);
        }

        await FinishActivityAsync(playerId, progress, summary);
        return summary;
    }

    public async Task<PlayerProgressView> GetProgressAsync(string playerId)
    {
        var progress = await _context.PlayerProgresses.AsNoTracking().FirstOrDefaultAsync(item => item.PlayerId == playerId);
        var xp = progress?.XpPoints ?? 0;
        var level = XpRules.LevelForXp(xp);
        var recent = await _context.XpTransactions
            .AsNoTracking()
            .Where(item => item.PlayerId == playerId && item.Amount > 0)
            .OrderByDescending(item => item.CreatedAt)
            .Take(10)
            .Select(item => new XpEntryView(item.CreatedAt, item.Amount, item.Reason))
            .ToListAsync();

        return new PlayerProgressView
        {
            XpPoints = xp,
            Level = level,
            LevelTitle = XpRules.LevelTitle(level),
            XpIntoLevel = xp - XpRules.XpRequiredForLevel(level),
            XpForNextLevel = XpRules.XpRequiredForLevel(level + 1) - XpRules.XpRequiredForLevel(level),
            CurrentStreak = StreakRules.Current(progress?.DailyStreak ?? 0, progress?.LastActivityDate, DateTime.UtcNow),
            LongestStreak = progress?.LongestStreak ?? 0,
            RecentXp = recent
        };
    }

    public async Task<IReadOnlyList<BadgeView>> GetBadgesAsync(string playerId)
    {
        var badges = await _context.Badges.AsNoTracking().OrderBy(badge => badge.Threshold).ToListAsync();
        var earned = await _context.UserBadges.AsNoTracking()
            .Where(item => item.PlayerId == playerId)
            .ToDictionaryAsync(item => item.BadgeId, item => item.EarnedAt);
        var longest = await _context.PlayerProgresses.AsNoTracking()
            .Where(item => item.PlayerId == playerId).Select(item => item.LongestStreak).FirstOrDefaultAsync();
        var stats = await LoadBadgeStatsAsync(playerId, longest);

        return badges
            .Select(badge => new BadgeView(
                badge.Code,
                badge.Name,
                badge.Description,
                badge.Icon,
                badge.XpReward,
                earned.ContainsKey(badge.Id),
                earned.TryGetValue(badge.Id, out var at) ? at : null,
                Math.Min(stats.ValueFor(badge), badge.Threshold),
                badge.Threshold))
            .OrderByDescending(badge => badge.Earned)
            .ThenBy(badge => badge.Threshold == 0 ? 1 : 1 - badge.Progress / (double)badge.Threshold)
            .ToList();
    }

    public async Task<IReadOnlyList<DailyQuestView>> GetDailyQuestsAsync(string playerId)
    {
        var today = DateTime.UtcNow.Date;
        var counts = await LoadQuestCountsAsync(playerId, today);
        var keys = DailyQuestCatalog.All.Select(quest => DailyQuestCatalog.SourceKey(quest, today)).ToList();
        var claimed = (await _context.XpTransactions.AsNoTracking()
                .Where(item => item.PlayerId == playerId && keys.Contains(item.SourceKey))
                .Select(item => item.SourceKey)
                .ToListAsync())
            .ToHashSet();

        return DailyQuestCatalog.All
            .Select(quest =>
            {
                var progress = counts[quest.Metric];
                return new DailyQuestView(
                    quest.Code, quest.Title, quest.Icon,
                    Math.Min(progress, quest.Target), quest.Target, quest.XpReward,
                    claimed.Contains(DailyQuestCatalog.SourceKey(quest, today)) || progress >= quest.Target);
            })
            .ToList();
    }

    public async Task<int> GetXpForSessionAsync(string playerId, int sessionId)
    {
        var keys = new[] { $"game:{sessionId}", $"perfect:{sessionId}", $"improve:{sessionId}" };
        return await _context.XpTransactions
            .Where(item => item.PlayerId == playerId && keys.Contains(item.SourceKey))
            .SumAsync(item => item.Amount);
    }

    // ------------------------------------------------------------------------------------------

    private async Task FinishActivityAsync(string playerId, PlayerProgress progress, RewardSummary summary)
    {
        var today = DateTime.UtcNow.Date;
        progress.DailyStreak = StreakRules.Next(progress.DailyStreak, progress.LastActivityDate, today);
        progress.LongestStreak = Math.Max(progress.LongestStreak, progress.DailyStreak);
        progress.LastActivityDate = today;
        await _context.SaveChangesAsync();

        await AwardQuestsAsync(playerId, today, summary);
        await ApplyProgressionAsync(playerId, progress, summary);
    }

    /// <summary>
    /// Skills and zones first (they grant XP and count for badges), then badges, then the XP balance,
    /// and finally what depends on the final XP: fox evolution and accessories.
    /// </summary>
    private async Task ApplyProgressionAsync(string playerId, PlayerProgress progress, RewardSummary summary)
    {
        await _progression.ApplyLearningRewardsAsync(playerId, summary);
        await AwardBadgesAsync(playerId, progress.LongestStreak, summary);
        await RefreshBalanceAsync(playerId, progress);

        await _progression.ApplyCompanionRewardsAsync(playerId, summary);
        // Zones unlocked by the new level may have granted XP as well.
        await RefreshBalanceAsync(playerId, progress);

        summary.LevelAfter = progress.CurrentLevel;
    }

    private async Task RefreshBalanceAsync(string playerId, PlayerProgress progress)
    {
        // The balance is always the sum of the ledger, so it can never drift from the recorded rewards.
        progress.XpPoints = await _context.XpTransactions.Where(item => item.PlayerId == playerId).SumAsync(item => item.Amount);
        progress.CurrentLevel = XpRules.LevelForXp(progress.XpPoints);
        await _context.SaveChangesAsync();
    }

    private async Task AwardQuestsAsync(string playerId, DateTime today, RewardSummary summary)
    {
        var counts = await LoadQuestCountsAsync(playerId, today);
        foreach (var quest in DailyQuestCatalog.All)
        {
            if (counts[quest.Metric] < quest.Target)
            {
                continue;
            }

            if (await AddLedgerAsync(playerId, DailyQuestCatalog.SourceKey(quest, today), quest.XpReward, $"Daily quest: {quest.Title}", summary))
            {
                summary.CompletedQuests.Add(new DailyQuestView(quest.Code, quest.Title, quest.Icon, quest.Target, quest.Target, quest.XpReward, true));
            }
        }
    }

    private async Task AwardBadgesAsync(string playerId, int longestStreak, RewardSummary summary)
    {
        var earnedIds = await _context.UserBadges.Where(item => item.PlayerId == playerId).Select(item => item.BadgeId).ToListAsync();
        var candidates = await _context.Badges.Where(badge => !earnedIds.Contains(badge.Id)).ToListAsync();
        if (candidates.Count == 0)
        {
            return;
        }

        var stats = await LoadBadgeStatsAsync(playerId, longestStreak);
        foreach (var badge in candidates.Where(badge => stats.ValueFor(badge) >= badge.Threshold))
        {
            _context.UserBadges.Add(new UserBadge { PlayerId = playerId, BadgeId = badge.Id, EarnedAt = DateTime.UtcNow });
            if (!await RewardLedger.TrySaveAsync<UserBadge>(_context))
            {
                continue; // Awarded concurrently.
            }

            summary.NewBadges.Add(new BadgeView(badge.Code, badge.Name, badge.Description, badge.Icon, badge.XpReward, true, DateTime.UtcNow, badge.Threshold, badge.Threshold));
            if (badge.XpReward > 0)
            {
                await AddLedgerAsync(playerId, $"badge:{badge.Code}", badge.XpReward, $"Badge earned: {badge.Name}", summary);
            }
        }
    }

    private async Task<Dictionary<DailyQuestMetric, int>> LoadQuestCountsAsync(string playerId, DateTime today)
    {
        var correctInGames = await _context.SessionAnswers.CountAsync(answer =>
            answer.GameSession.PlayerId == playerId && answer.IsCorrect && answer.AnsweredAt >= today);
        var revisions = await _context.RevisionAttempts.Where(attempt => attempt.PlayerId == playerId && attempt.AttemptedAt >= today)
            .GroupBy(attempt => attempt.IsCorrect)
            .Select(group => new { IsCorrect = group.Key, Count = group.Count() })
            .ToListAsync();
        var games = await _context.GameSessions.CountAsync(session => session.PlayerId == playerId && session.CompletedAt >= today);
        var improvements = await _context.XpTransactions.CountAsync(item =>
            item.PlayerId == playerId && item.SourceKey.StartsWith("improve:") && item.CreatedAt >= today);

        return new Dictionary<DailyQuestMetric, int>
        {
            [DailyQuestMetric.CorrectAnswers] = correctInGames + revisions.Where(row => row.IsCorrect).Sum(row => row.Count),
            [DailyQuestMetric.GamesCompleted] = games,
            [DailyQuestMetric.RevisionsCompleted] = revisions.Sum(row => row.Count),
            [DailyQuestMetric.ScoreImprovements] = improvements
        };
    }

    private async Task<BadgeStats> LoadBadgeStatsAsync(string playerId, int longestStreak)
    {
        var sessions = await _context.GameSessions.AsNoTracking()
            .Where(session => session.PlayerId == playerId && session.CompletedAt != null)
            .GroupBy(session => session.CategoryId)
            .Select(group => new
            {
                CategoryId = group.Key,
                Games = group.Count(),
                Perfect = group.Count(session => session.TotalQuestions > 0 && session.CorrectAnswers == session.TotalQuestions)
            })
            .ToListAsync();

        var correctByCategory = await _context.SessionAnswers.AsNoTracking()
            .Where(answer => answer.GameSession.PlayerId == playerId && answer.IsCorrect)
            .GroupBy(answer => answer.Question.CategoryId)
            .Select(group => new { CategoryId = group.Key, Count = group.Count() })
            .ToListAsync();

        return new BadgeStats
        {
            GamesCompleted = sessions.Sum(row => row.Games),
            PerfectGames = sessions.Sum(row => row.Perfect),
            GamesByCategory = sessions.ToDictionary(row => row.CategoryId, row => row.Games),
            CorrectByCategory = correctByCategory.ToDictionary(row => row.CategoryId, row => row.Count),
            CorrectAnswers = correctByCategory.Sum(row => row.Count),
            QuestionsMastered = await _context.QuestionReviews.CountAsync(review => review.PlayerId == playerId && review.IsMastered),
            RevisionsCompleted = await _context.RevisionAttempts.CountAsync(attempt => attempt.PlayerId == playerId && attempt.IsCorrect),
            LongestStreak = longestStreak,
            Rewards = (await _context.PlayerRewards.AsNoTracking()
                    .Where(reward => reward.PlayerId == playerId)
                    .GroupBy(reward => reward.Kind)
                    .Select(group => new { group.Key, Count = group.Count() })
                    .ToListAsync())
                .ToDictionary(row => row.Key, row => row.Count)
        };
    }

    private Task<bool> LedgerHasAsync(string playerId, string key) => RewardLedger.HasXpAsync(_context, playerId, key);

    /// <summary>Adds a ledger entry unless one already exists for the key. Returns true when added.</summary>
    private Task<bool> AddLedgerAsync(string playerId, string key, int amount, string reason, RewardSummary summary) =>
        RewardLedger.AddXpAsync(_context, playerId, key, amount, reason, summary);

    private async Task<PlayerProgress> GetOrCreateProgressAsync(string playerId)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            throw new UnauthorizedAccessException("A signed-in student is required.");
        }

        var progress = await _context.PlayerProgresses.FirstOrDefaultAsync(item => item.PlayerId == playerId);
        if (progress is not null)
        {
            return progress;
        }

        progress = new PlayerProgress { PlayerId = playerId, CurrentLevel = 1 };
        _context.PlayerProgresses.Add(progress);
        await _context.SaveChangesAsync();
        return progress;
    }

    private sealed class BadgeStats
    {
        public int GamesCompleted { get; init; }
        public int PerfectGames { get; init; }
        public int CorrectAnswers { get; init; }
        public int QuestionsMastered { get; init; }
        public int RevisionsCompleted { get; init; }
        public int LongestStreak { get; init; }
        public Dictionary<int, int> GamesByCategory { get; init; } = new();
        public Dictionary<int, int> CorrectByCategory { get; init; } = new();
        public Dictionary<RewardKind, int> Rewards { get; init; } = new();

        public int ValueFor(Badge badge) => badge.Criteria switch
        {
            BadgeCriteria.BossesDefeated => Rewards.GetValueOrDefault(RewardKind.BossDefeated),
            BadgeCriteria.SkillsMastered => Rewards.GetValueOrDefault(RewardKind.SkillMastered),
            BadgeCriteria.ZonesCompleted => Rewards.GetValueOrDefault(RewardKind.ZoneCompleted),
            BadgeCriteria.GamesCompleted => GamesCompleted,
            BadgeCriteria.PerfectGames => PerfectGames,
            BadgeCriteria.CategoryGamesCompleted => badge.CategoryId is { } id && GamesByCategory.TryGetValue(id, out var games) ? games : 0,
            BadgeCriteria.CategoryCorrectAnswers => badge.CategoryId is { } id && CorrectByCategory.TryGetValue(id, out var correct) ? correct : 0,
            BadgeCriteria.QuestionsMastered => QuestionsMastered,
            BadgeCriteria.RevisionsCompleted => RevisionsCompleted,
            BadgeCriteria.StreakDays => LongestStreak,
            BadgeCriteria.CorrectAnswers => CorrectAnswers,
            _ => 0
        };
    }
}
