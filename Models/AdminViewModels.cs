namespace Responde.Models;

public record UserOption(Guid Id, string Name);

public class AuditRowViewModel
{
    public DateTime At { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? UserRole { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Entity { get; set; } = string.Empty;
    public string? Details { get; set; }
}

public class AuditLogsViewModel
{
    public List<AuditRowViewModel> Rows { get; set; } = new();

    public string? Type { get; set; }
    public Guid? UserId { get; set; }
    public string? Q { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    public List<string> Actions { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    public bool HasFilters => !string.IsNullOrEmpty(Type) || UserId.HasValue || !string.IsNullOrWhiteSpace(Q)
                              || From.HasValue || To.HasValue;
}

public static class AuditFormat
{
    public static string ActionLabel(string action) => action switch
    {
        "ReportVerified" => "Report verified",
        "ReportEdited" => "Report edited",
        "TeamsAssigned" => "Teams assigned",
        "AssignmentStatusChanged" => "Assignment status changed",
        "ReportResolved" => "Report resolved",
        "SignedIn" => "Signed in",
        "SignedOut" => "Signed out",
        "SignInFailed" => "Sign-in failed",
        _ => System.Text.RegularExpressions.Regex.Replace(action, "(?<=[a-z])(?=[A-Z])", " ")
    };

    public static string ActionBadge(string action) => action switch
    {
        "SignInFailed" => "badge-critical",
        "ReportResolved" => "badge-active",
        "ReportEdited" => "badge-warning",
        "SignedIn" or "SignedOut" => "badge-neutral",
        _ => "badge-info"
    };
}