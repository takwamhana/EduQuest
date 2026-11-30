
namespace EduQuest.Domain.Entities;

public class UserBadge
{
    public int Id { get; set; }

    public string PlayerId { get; set; } = string.Empty;

    public int BadgeId { get; set; }

    public DateTime EarnedAt { get; set; } = DateTime.UtcNow;

    public Badge Badge { get; set; } = null!;
}
