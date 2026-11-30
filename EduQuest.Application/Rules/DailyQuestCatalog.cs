namespace EduQuest.Application.Rules;

public enum DailyQuestMetric
{
    CorrectAnswers,
    GamesCompleted,
    RevisionsCompleted,
    ScoreImprovements
}

public sealed record DailyQuestDefinition(string Code, string Title, string Icon, DailyQuestMetric Metric, int Target, int XpReward);

/// <summary>Daily quests. Progress is computed from the student's real activity of the current UTC day.</summary>
public static class DailyQuestCatalog
{
    public static readonly IReadOnlyList<DailyQuestDefinition> All = new[]
    {
        new DailyQuestDefinition("CORRECT_10", "Answer 10 questions correctly", "🎯", DailyQuestMetric.CorrectAnswers, 10, 20),
        new DailyQuestDefinition("GAMES_2", "Complete 2 games", "🎮", DailyQuestMetric.GamesCompleted, 2, 15),
        new DailyQuestDefinition("REVISE_5", "Revise 5 questions", "🔁", DailyQuestMetric.RevisionsCompleted, 5, 20),
        new DailyQuestDefinition("IMPROVE_1", "Beat your best score in a category and level", "📈", DailyQuestMetric.ScoreImprovements, 1, 25)
    };

    public static string SourceKey(DailyQuestDefinition quest, DateTime dayUtc) =>
        $"quest:{quest.Code}:{dayUtc:yyyyMMdd}";
}
