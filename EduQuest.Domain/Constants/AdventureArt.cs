namespace EduQuest.Domain.Constants;

/// <summary>
/// Keys of the illustrations available in the web application. Content stores only these keys, so
/// administrators can pick an illustration without uploading files.
/// </summary>
public static class AdventureArt
{
    public const string DefaultTheme = "kingdom";
    public const string DefaultLandmark = "village";
    public const string DefaultBossArt = "dragon";

    public static readonly IReadOnlyList<string> WorldThemes = new[] { "kingdom", "galaxy", "forest", "island" };

    public static readonly IReadOnlyList<string> Landmarks = new[]
    {
        "village", "castle", "cave", "mountain", "valley", "harbor",
        "lab", "planet", "station", "greenhouse", "volcano",
        "river", "garden", "falls", "tree",
        "temple", "bridge", "maze", "lighthouse"
    };

    public static readonly IReadOnlyList<string> BossArt = new[] { "dragon", "golem", "monster", "keeper", "robot" };

    public static readonly IReadOnlyList<string> AccessoryArt = new[]
    {
        "explorer-hat", "wizard-hat", "crown", "red-scarf", "star-scarf", "dragon-scarf",
        "sparkles", "golden-aura", "arctic-fur", "midnight-fur"
    };
}
