using Responde.Models;

namespace Responde.Tests.Models;

public class TrackReportViewModelTests
{
    [Theory]
    [InlineData(ReportStatus.Submitted, "Received", 0, "badge-warning")]
    [InlineData(ReportStatus.Verified, "Verified", 1, "badge-info")]
    [InlineData(ReportStatus.Dispatched, "Help dispatched", 2, "badge-info")]
    [InlineData(ReportStatus.InProgress, "Rescue in progress", 3, "badge-active")]
    [InlineData(ReportStatus.Resolved, "Resolved", 4, "badge-neutral")]
    public void Describe_GivesPublicWording_ForEachProgressStatus(
        ReportStatus status, string label, int step, string badge)
    {
        var info = TrackReportViewModel.Describe(status);

        Assert.Equal(label, info.Label);
        Assert.Equal(step, info.Step);
        Assert.Equal(badge, info.BadgeClass);
    }

    [Fact]
    public void FalseReport_IsShownToThePublicAsClosed_WithNoProgressStep()
    {
        var info = TrackReportViewModel.Describe(ReportStatus.FalseReport);

        Assert.Equal("Closed", info.Label);
        Assert.Equal(-1, info.Step);
    }

    [Fact]
    public void EveryStatus_HasAPublicDescription()
    {
        foreach (var status in Enum.GetValues<ReportStatus>())
        {
            var info = TrackReportViewModel.Describe(status);

            Assert.NotEqual("Unknown", info.Label);
            Assert.False(string.IsNullOrWhiteSpace(info.Description));
        }
    }

    [Fact]
    public void ProgressBar_HasFiveStepsInOrder()
    {
        Assert.Equal(
            new[] { "Received", "Verified", "Dispatched", "In progress", "Resolved" },
            TrackReportViewModel.StepLabels);
    }

    [Fact]
    public void ProgressSteps_MatchTheStepLabels()
    {
        // the last label is Resolved, and Resolved is the last step index
        Assert.Equal(TrackReportViewModel.StepLabels.Length - 1,
            TrackReportViewModel.Describe(ReportStatus.Resolved).Step);
    }
}

public class TrackedReportTests
{
    [Fact]
    public void FormatPh_ConvertsUtcToPhilippineTime()
    {
        var utc = new DateTime(2026, 12, 19, 0, 40, 0, DateTimeKind.Utc);

        Assert.Equal("Dec 19, 2026, 8:40 AM PHT", TrackedReport.FormatPh(utc));
    }

    [Fact]
    public void FormatPh_RollsOverToTheNextDay()
    {
        // 20:30 UTC on Dec 31 is already 4:30 AM on Jan 1 in the Philippines
        var utc = new DateTime(2026, 12, 31, 20, 30, 0, DateTimeKind.Utc);

        Assert.Equal("Jan 1, 2027, 4:30 AM PHT", TrackedReport.FormatPh(utc));
    }

    [Fact]
    public void FormatPh_TreatsAnUnspecifiedKindAsUtc()
    {
        var unspecified = new DateTime(2026, 12, 19, 0, 40, 0, DateTimeKind.Unspecified);

        Assert.Equal("Dec 19, 2026, 8:40 AM PHT", TrackedReport.FormatPh(unspecified));
    }
}
