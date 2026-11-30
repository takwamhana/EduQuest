namespace EduQuest.Domain.Entities;

/// <summary>
/// Records one-time content seeds so that questions an administrator deletes are not re-created
/// on the next application start.
/// </summary>
public class SeedHistory
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty;
    public DateTime AppliedAt { get; set; } = DateTime.UtcNow;
}
