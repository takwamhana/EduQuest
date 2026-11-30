using EduQuest.Application.Models;

namespace EduQuest.Web.Services;

/// <summary>
/// Holds the reward summary of a just-finished game for the results page of the same circuit.
/// Display-only: the rewards themselves are already persisted by the gamification service.
/// </summary>
public sealed class RewardNotifications
{
    private readonly Dictionary<int, RewardSummary> _bySession = new();

    public void Store(int sessionId, RewardSummary summary) => _bySession[sessionId] = summary;

    public RewardSummary? Take(int sessionId) => _bySession.Remove(sessionId, out var summary) ? summary : null;
}
