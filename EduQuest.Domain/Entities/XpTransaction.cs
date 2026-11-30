namespace EduQuest.Domain.Entities;

/// <summary>
/// XP ledger entry. SourceKey is unique per player (for example "game:42" or
/// "quest:GAMES_2:20261129"), which makes every reward idempotent and prevents double awarding.
/// </summary>
public class XpTransaction
{
    public int Id { get; set; }
    public string PlayerId { get; set; } = string.Empty;
    public int Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string SourceKey { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
