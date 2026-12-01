namespace EduQuest.Application.Rules;

public enum FoxMoment
{
    Greeting,
    FirstVisit,
    DailyMissions,
    Success,
    Encourage,
    Hint,
    Review,
    ZoneUnlocked,
    SkillMastered,
    BossReady,
    BossVictory,
    BossDefeat,
    Evolution,
    LevelUp,
    AllDone
}

/// <summary>Values a fox message may mention. Missing values fall back to generic wording.</summary>
public sealed record FoxContext(
    string PlayerName,
    string FoxName,
    string? Skill = null,
    string? Zone = null,
    string? Boss = null,
    string? Stage = null,
    int Count = 0);

/// <summary>
/// The fox's lines. These are deterministic, rule-based messages (no AI): the moment decides the
/// set of lines, and a seed chosen by the caller (day, question, session...) picks one, so the fox
/// varies what it says without repeating the same sentence every time.
/// </summary>
public static class FoxMessages
{
    private static readonly IReadOnlyDictionary<FoxMoment, string[]> Lines = new Dictionary<FoxMoment, string[]>
    {
        [FoxMoment.FirstVisit] = new[]
        {
            "Hi {player}! I'm {fox}. Every lesson is an adventure — let's pick our first zone on the map!",
            "Welcome, {player}! I'm {fox}, your fox companion. The map is waiting for us!"
        },
        [FoxMoment.Greeting] = new[]
        {
            "Welcome back, {player}! Ready for today's adventure?",
            "There you are, {player}! My tail was wagging all morning.",
            "Hello {player}! Shall we explore something new today?",
            "{player}! Let's turn some stars on the map today.",
            "Good to see you, {player}. Every visit makes us stronger!"
        },
        [FoxMoment.DailyMissions] = new[]
        {
            "Today's quests are on the board. {count} still to go — we've got this!",
            "I sniffed out today's quests: {count} left to finish.",
            "{count} daily quests are still open. Each one is worth extra XP!"
        },
        [FoxMoment.Success] = new[]
        {
            "Yes! That's exactly right!",
            "Brilliant answer, {player}!",
            "You nailed it! My ears are standing up with pride.",
            "Correct! You're getting faster every time.",
            "That's the one! Keep going!"
        },
        [FoxMoment.Encourage] = new[]
        {
            "Not quite — but now you know the trick. Read the explanation and try the next one!",
            "Mistakes are how explorers learn the map. You'll get it next time!",
            "Oops! Don't worry, I've saved this one for the Revision Room.",
            "Close! Take a deep breath — the next question is a fresh start.",
            "Even legendary foxes miss sometimes. Let's learn from this one."
        },
        [FoxMoment.Hint] = new[]
        {
            "Psst… I hid one answer that is definitely wrong. Look carefully at the others!",
            "Let me help: I've sniffed out one wrong answer and removed it.",
            "Here's a clue — one wrong answer is gone. Think it through!"
        },
        [FoxMoment.Review] = new[]
        {
            "{skill} could use a little practice. Shall we train it together?",
            "I noticed {skill} was tricky. A short mission will make it stick!",
            "Let's polish {skill} — a quick review today makes tomorrow easier."
        },
        [FoxMoment.ZoneUnlocked] = new[]
        {
            "A new path has opened: {zone} is unlocked! Let's go and see!",
            "Look at the map — {zone} is now open for exploring!"
        },
        [FoxMoment.SkillMastered] = new[]
        {
            "You mastered {skill}! That branch of your skill tree is glowing now.",
            "{skill}: mastered! New skills are opening up on your tree."
        },
        [FoxMoment.BossReady] = new[]
        {
            "I can hear the {boss} roaring… you are ready to face it!",
            "The {boss} is waiting. With your skills, we can win this!"
        },
        [FoxMoment.BossVictory] = new[]
        {
            "WE DID IT! The {boss} is defeated! You were amazing!",
            "Victory! The {boss} bows to your knowledge, {player}!",
            "The {boss} didn't stand a chance. What a hero!"
        },
        [FoxMoment.BossDefeat] = new[]
        {
            "The {boss} was tough today. Let's train a bit and come back stronger!",
            "We'll get the {boss} next time. Practice the skills it uses and try again!"
        },
        [FoxMoment.Evolution] = new[]
        {
            "Whoa… I feel different! I've evolved into a {stage}! Thank you, {player}!",
            "Look at me! I'm a {stage} now — all thanks to your hard work!"
        },
        [FoxMoment.LevelUp] = new[]
        {
            "Level up! You're getting stronger, {player}!",
            "New level reached! The realm has noticed you."
        },
        [FoxMoment.AllDone] = new[]
        {
            "Every daily quest is done! Time for a well-deserved rest… or one more adventure?",
            "All of today's quests complete. You're unstoppable, {player}!"
        }
    };

    public static string Say(FoxMoment moment, FoxContext context, int seed = 0)
    {
        var lines = Lines[moment];
        var line = lines[(int)((uint)seed % (uint)lines.Length)];
        return line
            .Replace("{player}", string.IsNullOrWhiteSpace(context.PlayerName) ? "explorer" : context.PlayerName)
            .Replace("{fox}", context.FoxName)
            .Replace("{skill}", context.Skill ?? "this skill")
            .Replace("{zone}", context.Zone ?? "a new zone")
            .Replace("{boss}", context.Boss ?? "boss")
            .Replace("{stage}", context.Stage ?? "new form")
            .Replace("{count}", context.Count.ToString());
    }

    /// <summary>A seed that changes every day, so greetings vary from one day to the next.</summary>
    public static int DailySeed(string playerId, DateTime utcNow) =>
        unchecked(utcNow.DayOfYear * 31 + utcNow.Year + StableHash(playerId));

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 17;
            foreach (var character in value)
            {
                hash = hash * 31 + character;
            }
            return hash;
        }
    }
}
