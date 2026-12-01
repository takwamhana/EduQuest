namespace EduQuest.Domain.Entities;

/// <summary>
/// A topic of a category. On the adventure map each topic is a zone of its world
/// (for example Addition → "Addition Village").
/// </summary>
public class Topic
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public int CategoryId { get; set; }

    /// <summary>Name of the zone on the world map. Falls back to <see cref="Name"/> when empty.</summary>
    public string ZoneName { get; set; } = string.Empty;

    /// <summary>Illustration of the zone (see <see cref="Constants.AdventureArt.Landmarks"/>).</summary>
    public string Landmark { get; set; } = Constants.AdventureArt.DefaultLandmark;

    /// <summary>Position of the zone along the world path.</summary>
    public int DisplayOrder { get; set; }

    /// <summary>Additional unlock condition: the player level needed to enter the zone.</summary>
    public int RequiredPlayerLevel { get; set; } = 1;

    public Category Category { get; set; } = null!;

    public ICollection<Question> Questions { get; set; } = new List<Question>();

    public ICollection<Skill> Skills { get; set; } = new List<Skill>();

    public string DisplayZoneName => string.IsNullOrWhiteSpace(ZoneName) ? Name : ZoneName;
}
