namespace Responde.Models;

// The four numbers on the dispatcher Overview.
public class OverviewViewModel
{
    public int ActiveIncidents { get; set; }       // Unresolved / False reports
    public int ReceivedToday { get; set; }         // Keeps track of reports each day
    public int AwaitingVerification { get; set; }
    public int TeamsDeployed { get; set; }         // Busy/Unavailable teams
    public int TeamsAvailable { get; set; }
    public int TeamsTotal { get; set; }
    public int ResolvedToday { get; set; }
    public int? AvgResolutionMinutes { get; set; } // created -> resolved, for tickets resolved today

    public string ActiveSub => $"+{ReceivedToday} today";
    public string AwaitingSub => AwaitingVerification == 0 ? "All caught up" : "Needs review";
    public string TeamsSub => $"{TeamsAvailable} of {TeamsTotal} teams available";
    public string ResolvedSub => AvgResolutionMinutes is int m ? $"Avg. {m} min" : "No resolved tickets yet";
}