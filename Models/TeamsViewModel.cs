namespace Responde.Models;

public class TeamAssignmentLine
{
    public int ReportId { get; set; }
    public string ReferenceCode { get; set; } = string.Empty;
    public string EmergencyType { get; set; } = string.Empty;
    public AssignmentStatus Status { get; set; }
}

public class TeamCardViewModel
{
    public int TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string? TeamDescription { get; set; }
    public TeamAvailability Availability { get; set; }
    public int MemberCount { get; set; }
    public List<TeamAssignmentLine> ActiveAssignments { get; set; } = new();
}

public class TeamsViewModel
{
    public List<TeamCardViewModel> Teams { get; set; } = new();

    public int AvailableCount => Teams.Count(t => t.Availability == TeamAvailability.Available);
    public int BusyCount => Teams.Count(t => t.Availability == TeamAvailability.Busy);
    public int OfflineCount => Teams.Count(t => t.Availability == TeamAvailability.Offline);
}