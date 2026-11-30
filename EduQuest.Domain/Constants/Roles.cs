namespace EduQuest.Domain.Constants;

/// <summary>
/// Identity role names. Add new roles (for example Teacher) here; authorization uses these
/// constants everywhere, so a new role only needs pages/policies, not a redesign.
/// </summary>
public static class Roles
{
    public const string Student = "Student";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = new[] { Student, Admin };
}
