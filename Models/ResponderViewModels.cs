using System.Globalization;

namespace Responde.Models;

// Represents a ticket in the Assignments or History lists
public class ResponderTicketCard
{
    public int AssignmentId { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public string EmergencyType { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public AssignmentStatus Status { get; set; }
    public DateTime AssignedAt { get; set; }
    public DateTime? ClosedAt { get; set; }    
    public bool IsNew { get; set; }              
}

public class UpdateLine
{
    public AssignmentStatus Status { get; set; }
    public string? Notes { get; set; }
    public DateTime At { get; set; }
}

public class OtherTeamLine
{
    public string TeamName { get; set; } = string.Empty;
    public AssignmentStatus Status { get; set; }
}

public record TimelineItem(DateTime? At, string Title, string? Notes, bool Done);

public class ResponderTicketDetails
{
    public int AssignmentId { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public string EmergencyType { get; set; } = string.Empty;
    public string IncidentLoc { get; set; } = string.Empty;
    public string IncidentDescription { get; set; } = string.Empty;
    public string? ReporterName { get; set; }
    public string? ContactNumber { get; set; }
    public DateTime ReportCreatedAt { get; set; }
    public DateTime AssignedAt { get; set; }
    public AssignmentStatus Status { get; set; }
    public string TeamName { get; set; } = string.Empty;

    public List<UpdateLine> Updates { get; set; } = new();
    public List<OtherTeamLine> OtherTeams { get; set; } = new();
    public List<TimelineItem> Timeline { get; set; } = new();

    public bool IsActive => Status is AssignmentStatus.Assigned or AssignmentStatus.EnRoute or AssignmentStatus.OnScene;

    public AssignmentStatus? NextStatus => Status switch
    {
        AssignmentStatus.Assigned => AssignmentStatus.EnRoute,
        AssignmentStatus.EnRoute => AssignmentStatus.OnScene,
        AssignmentStatus.OnScene => AssignmentStatus.Completed,
        _ => null
    };

    public string NextLabel => Status switch
    {
        AssignmentStatus.Assigned => "Start response (en route)",
        AssignmentStatus.EnRoute => "Arrived on scene",
        AssignmentStatus.OnScene => "Mark completed",
        _ => string.Empty
    };
}

public static class ResponderFormat
{
    private static DateTimeOffset ToPh(DateTime utc) =>
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(8));

    public static string When(DateTime utc)
    {
        var ph = ToPh(utc);
        var today = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).Date;
        return ph.Date == today
            ? ph.ToString("h:mm tt", CultureInfo.InvariantCulture)
            : ph.ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture);
    }
}