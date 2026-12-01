namespace EduQuest.Domain.Entities;

/// <summary>
/// A subject. On the adventure map each category is a world (for example Math → "Math Kingdom").
/// </summary>
public class Category
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    /// <summary>Short emoji or symbol shown on cards.</summary>
    public string Icon { get; set; } = "🎮";

    public bool IsActive { get; set; } = true;

    /// <summary>Name of the world on the adventure map. Falls back to <see cref="Name"/> when empty.</summary>
    public string WorldName { get; set; } = string.Empty;

    /// <summary>Scenery of the world map (see <see cref="Constants.AdventureArt.WorldThemes"/>).</summary>
    public string Theme { get; set; } = Constants.AdventureArt.DefaultTheme;

    /// <summary>Main colour of the world, as a #rrggbb value.</summary>
    public string Color { get; set; } = "#7c5cff";

    /// <summary>Position of the world on the realm map.</summary>
    public int DisplayOrder { get; set; }

    // Navigation properties

    public ICollection<Question> Questions { get; set; }
        = new List<Question>();

    public ICollection<Topic> Topics { get; set; }
        = new List<Topic>();

    public string DisplayWorldName => string.IsNullOrWhiteSpace(WorldName) ? Name : WorldName;
}
