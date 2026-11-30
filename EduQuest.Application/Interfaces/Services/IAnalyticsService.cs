using EduQuest.Application.Models;

namespace EduQuest.Application.Interfaces.Services;

public interface IAnalyticsService
{
    /// <summary>Everything the student dashboard shows, computed from the player's real activity.</summary>
    Task<StudentDashboardMetrics> GetStudentMetricsAsync(string playerId);

    Task<IReadOnlyList<TopicPerformance>> GetTopicPerformanceAsync(string playerId, int? categoryId = null);

    Task<IReadOnlyList<Recommendation>> GetRecommendationsAsync(string playerId, int max = 4);

    /// <summary>Global platform statistics. Requires the Admin role.</summary>
    Task<AdminDashboardMetrics> GetAdminMetricsAsync();
}
