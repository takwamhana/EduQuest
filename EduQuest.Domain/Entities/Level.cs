
namespace EduQuest.Domain.Entities;

public class Level
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public int LevelNumber { get; set; }

    public int RequiredScore { get; set; }

    public ICollection<Question> Questions { get; set; }
        = new List<Question>();
}
