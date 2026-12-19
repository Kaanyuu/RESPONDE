using System.Globalization;

namespace Responde.Models;

public readonly record struct PublicStatusInfo(string Label, string Description, string BadgeClass, int Step);

// Only the fields the public is allowed to see. No location, description, contact or team details.
public class TrackedReport
{
    public string ReferenceCode { get; set; } = string.Empty;
    public string EmergencyType { get; set; } = string.Empty;
    public ReportStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }


    // Format to PH time zone for display to the public. The DB stores UTC.
    public static string FormatPh(DateTime utc)
    {
        var ph = new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(TimeSpan.FromHours(8));
        return ph.ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture) + " PHT";
    }
}

public class TrackReportViewModel
{
    public string? Code { get; set; }
    public string? Error { get; set; }
    public TrackedReport? Result { get; set; }


    // Labels of the progress bar, in order (Step index 0..4)
    public static readonly string[] StepLabels = { "Received", "Verified", "Dispatched", "In progress", "Resolved" };
    

    public static PublicStatusInfo Describe(ReportStatus status) => status switch
    {
        ReportStatus.Submitted => new("Received",
            "Your report has been received and is waiting for a dispatcher to review it.", "badge-warning", 0),
        ReportStatus.Verified => new("Verified",
            "A dispatcher has verified your report and is arranging a rescue team.", "badge-info", 1),
        ReportStatus.Dispatched => new("Help dispatched",
            "A rescue team has been assigned to your report.", "badge-info", 2),
        ReportStatus.InProgress => new("Rescue in progress",
            "A rescue team is responding to your report.", "badge-active", 3),
        ReportStatus.Resolved => new("Resolved",
            "The dispatcher has confirmed that this incident has been addressed.", "badge-neutral", 4),
        ReportStatus.FalseReport => new("Closed",
            "This report was reviewed and closed. If you still need help, submit a new report.", "badge-neutral", -1),
        _ => new("Unknown", "The status of this report is not available.", "badge-neutral", -1)
    };
}