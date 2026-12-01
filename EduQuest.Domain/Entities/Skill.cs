namespace EduQuest.Domain.Entities;

/// <summary>
/// A competency of the skill tree. A skill covers exactly one topic at one difficulty level, so the
/// questions that train it are the questions of that topic and level, and playing that topic at
/// that level is the skill's mission.
/// </summary>
public class Skill
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int TopicId { get; set; }

    public int LevelId { get; set; }

    /// <summary>Mastery percentage (0-100) at which the skill counts as mastered.</summary>
    public int MasteryThreshold { get; set; } = 80;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Topic Topic { get; set; } = null!;

    public Level Level { get; set; } = null!;

    /// <summary>Skills that must be mastered before this one unlocks.</summary>
    public ICollection<SkillPrerequisite> Prerequisites { get; set; } = new List<SkillPrerequisite>();

    /// <summary>Skills that require this one.</summary>
    public ICollection<SkillPrerequisite> RequiredBy { get; set; } = new List<SkillPrerequisite>();
}

public class SkillPrerequisite
{
    public int SkillId { get; set; }

    public int PrerequisiteSkillId { get; set; }

    public Skill Skill { get; set; } = null!;

    public Skill PrerequisiteSkill { get; set; } = null!;
}
