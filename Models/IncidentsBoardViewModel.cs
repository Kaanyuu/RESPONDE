namespace Responde.Models;

// This represents one ticket card on the board
public class IncidentCardViewModel
{
    public int ReportId { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public string EmergencyType { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public ReportStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public int TeamsTotal { get; set; }         
    public int TeamsDone { get; set; }           
    public bool HasCompleted { get; set; }       

    public bool ReadyToResolve => Status == ReportStatus.InProgress && TeamsTotal > 0
                                  && TeamsDone == TeamsTotal && HasCompleted;
}

public class BoardColumn
{
    public string Title { get; set; } = string.Empty;
    public string Css { get; set; } = string.Empty;          // submitted | verified | dispatched | progress | closed
    public ReportStatus[] Statuses { get; set; } = Array.Empty<ReportStatus>();
    public bool OldestFirst { get; set; }                     // longest-waiting tickets on top
    public List<IncidentCardViewModel> Cards { get; set; } = new();
}

public class AssignmentLine
{
    public string TeamName { get; set; } = string.Empty;
    public AssignmentStatus Status { get; set; }
}

// Details panel on the right
public class IncidentDetailsViewModel
{
    public int ReportId { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public string EmergencyType { get; set; } = string.Empty;
    public ReportStatus Status { get; set; }
    public string IncidentLoc { get; set; } = string.Empty;
    public string IncidentDescription { get; set; } = string.Empty;
    public string? ReporterName { get; set; }
    public string? ContactNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public List<AssignmentLine> Assignments { get; set; } = new();

    public bool CanAssign => Status is ReportStatus.Verified or ReportStatus.Dispatched or ReportStatus.InProgress;

    public int TeamsDone => Assignments.Count(a => a.Status is AssignmentStatus.Completed or AssignmentStatus.FalseReport);

    public bool ReadyToResolve => Status == ReportStatus.InProgress && Assignments.Count > 0
                                  && TeamsDone == Assignments.Count
                                  && Assignments.Any(a => a.Status == AssignmentStatus.Completed);
}


public class TeamOption
{
    public int TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string? TeamDescription { get; set; }
}

public class IncidentsBoardViewModel
{
    public List<BoardColumn> Columns { get; set; } = new();
    public IncidentDetailsViewModel? Selected { get; set; }
    public int? SelectedId { get; set; }
    public string? Query { get; set; }
    public List<TeamOption> AvailableTeams { get; set; } = new();
}
public static class IncidentFormat
{
    public static string StatusLabel(ReportStatus s) => s switch
    {
        ReportStatus.Submitted => "Unverified",
        ReportStatus.Verified => "Verified",
        ReportStatus.Dispatched => "Dispatched",
        ReportStatus.InProgress => "In progress",
        ReportStatus.Resolved => "Resolved",
        ReportStatus.FalseReport => "False report",
        _ => s.ToString()
    };

    public static string StatusBadge(ReportStatus s) => s switch
    {
        ReportStatus.Submitted => "badge-warning",
        ReportStatus.Verified => "badge-info",
        ReportStatus.Dispatched => "badge-info",
        ReportStatus.InProgress => "badge-active",
        _ => "badge-neutral"
    };

    public static string AssignmentLabel(AssignmentStatus s) => s switch
    {
        AssignmentStatus.Assigned => "Assigned",
        AssignmentStatus.EnRoute => "En route",
        AssignmentStatus.OnScene => "On scene",
        AssignmentStatus.Completed => "Completed",
        AssignmentStatus.FalseReport => "False report",
        _ => s.ToString()
    };

    public static string AssignmentBadge(AssignmentStatus s) => s switch
    {
        AssignmentStatus.Assigned => "badge-info",
        AssignmentStatus.EnRoute => "badge-active",
        AssignmentStatus.OnScene => "badge-active",
        _ => "badge-neutral"
    };

    public static string TeamLabel(TeamAvailability a) => a switch
    {
        TeamAvailability.Available => "Available",
        TeamAvailability.Busy => "Busy",
        TeamAvailability.Offline => "Offline",
        _ => a.ToString()
    };

    public static string TeamBadge(TeamAvailability a) => a switch
    {
        TeamAvailability.Available => "badge-active",
        TeamAvailability.Busy => "badge-warning",
        _ => "badge-neutral"
    };

    public static string TimeAgo(DateTime utc)
    {
        var span = DateTime.UtcNow - DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        if (span.TotalMinutes < 1) return "just now";
        if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} min ago";
        if (span.TotalHours < 24) return $"{(int)span.TotalHours} hr ago";
        return $"{(int)span.TotalDays} d ago";
    }
}