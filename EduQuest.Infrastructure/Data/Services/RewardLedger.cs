using EduQuest.Application.Models;
using EduQuest.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EduQuest.Infrastructure.Data.Services;

/// <summary>
/// Idempotent writes to the XP ledger and to the reward log. Unique indexes on
/// (PlayerId, SourceKey) and (PlayerId, Kind, ReferenceId) make every reward happen at most once,
/// even when two requests race.
/// </summary>
internal static class RewardLedger
{
    public static Task<bool> HasXpAsync(EduQuestDbContext context, string playerId, string key) =>
        context.XpTransactions.AnyAsync(item => item.PlayerId == playerId && item.SourceKey == key);

    /// <summary>Adds an XP entry unless one already exists for the key. Returns true when added.</summary>
    public static async Task<bool> AddXpAsync(EduQuestDbContext context, string playerId, string key, int amount, string reason, RewardSummary summary)
    {
        if (await HasXpAsync(context, playerId, key))
        {
            return false;
        }

        context.XpTransactions.Add(new XpTransaction
        {
            PlayerId = playerId,
            SourceKey = key,
            Amount = Math.Max(0, amount),
            Reason = reason.Length > 200 ? reason[..200] : reason,
            CreatedAt = DateTime.UtcNow
        });

        if (!await TrySaveAsync<XpTransaction>(context))
        {
            return false;
        }

        if (amount > 0)
        {
            summary.XpGained += amount;
            summary.Reasons.Add($"+{amount} XP · {reason}");
        }
        return true;
    }

    /// <summary>Records a one-time event. Returns true only the first time.</summary>
    public static async Task<bool> AddRewardAsync(EduQuestDbContext context, string playerId, RewardKind kind, int referenceId, string title)
    {
        if (await context.PlayerRewards.AnyAsync(item => item.PlayerId == playerId && item.Kind == kind && item.ReferenceId == referenceId))
        {
            return false;
        }

        context.PlayerRewards.Add(new PlayerReward
        {
            PlayerId = playerId,
            Kind = kind,
            ReferenceId = referenceId,
            Title = title.Length > 200 ? title[..200] : title,
            CreatedAt = DateTime.UtcNow
        });

        return await TrySaveAsync<PlayerReward>(context);
    }

    public static async Task<bool> TrySaveAsync<T>(EduQuestDbContext context) where T : class
    {
        try
        {
            await context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            // A unique index rejected a concurrent duplicate.
            foreach (var entry in context.ChangeTracker.Entries<T>().Where(entry => entry.State == EntityState.Added).ToList())
            {
                entry.State = EntityState.Detached;
            }
            return false;
        }
    }
}
