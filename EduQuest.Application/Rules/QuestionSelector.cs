namespace EduQuest.Application.Rules;

/// <summary>
/// Server-side random question selection. Questions the student has not seen recently are used
/// first; recently seen questions only fill the remaining slots (controlled repetition).
/// </summary>
public static class QuestionSelector
{
    public static IReadOnlyList<int> Select(
        IReadOnlyCollection<int> eligibleQuestionIds,
        IReadOnlySet<int> recentlySeenIds,
        int count,
        Random random)
    {
        if (count <= 0 || eligibleQuestionIds.Count == 0)
        {
            return Array.Empty<int>();
        }

        var distinct = eligibleQuestionIds.Distinct().ToList();
        var fresh = Shuffle(distinct.Where(id => !recentlySeenIds.Contains(id)), random);
        var seen = Shuffle(distinct.Where(recentlySeenIds.Contains), random);

        var selected = fresh.Take(count).ToList();
        if (selected.Count < count)
        {
            selected.AddRange(seen.Take(count - selected.Count));
        }

        // Shuffle the final order so the repeated questions are not always at the end.
        return Shuffle(selected, random);
    }

    public static List<T> Shuffle<T>(IEnumerable<T> source, Random random)
    {
        var list = source.ToList();
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    public static string SerializeOrder(IEnumerable<int> ids) => string.Join(',', ids);

    public static IReadOnlyList<int> ParseOrder(string? order) =>
        string.IsNullOrWhiteSpace(order)
            ? Array.Empty<int>()
            : order.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(part => int.TryParse(part, out var id) ? id : 0)
                .Where(id => id > 0)
                .ToList();
}
