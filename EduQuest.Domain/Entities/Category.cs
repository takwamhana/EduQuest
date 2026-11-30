
namespace EduQuest.Domain.Entities;

public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    /// <summary>Short emoji or symbol shown on cards.</summary>
    public string Icon { get; set; } = "🎮";

    public bool IsActive { get; set; } = true;

    // Navigation properties
    public ICollection<Question> Questions { get; set; }
        = new List<Question>();

    public ICollection<Topic> Topics { get; set; }
        = new List<Topic>();
}
