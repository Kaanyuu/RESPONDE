using Responde.Models;

namespace Responde.Tests.Models;

public class IncidentCardViewModelTests
{
    private static IncidentCardViewModel Card(
        ReportStatus status = ReportStatus.InProgress, int total = 2, int done = 2, bool completed = true) => new()
    {
        Status = status,
        TeamsTotal = total,
        TeamsDone = done,
        HasCompleted = completed
    };

    [Fact]
    public void ReadyToResolve_WhenEveryTeamIsDone_AndOneCompleted()
    {
        Assert.True(Card().ReadyToResolve);
    }

    [Fact]
    public void NotReady_WhenATeamIsStillWorking()
    {
        Assert.False(Card(done: 1).ReadyToResolve);
    }

    [Fact]
    public void NotReady_WhenNoTeamActuallyCompleted()
    {
        // every team called it a false report
        Assert.False(Card(completed: false).ReadyToResolve);
    }

    [Fact]
    public void NotReady_WhenNoTeamIsAssigned()
    {
        Assert.False(Card(total: 0, done: 0).ReadyToResolve);
    }

    [Theory]
    [InlineData(ReportStatus.Submitted)]
    [InlineData(ReportStatus.Verified)]
    [InlineData(ReportStatus.Dispatched)]
    [InlineData(ReportStatus.Resolved)]
    [InlineData(ReportStatus.FalseReport)]
    public void NotReady_UnlessTheReportIsInProgress(ReportStatus status)
    {
        Assert.False(Card(status: status).ReadyToResolve);
    }
}

public class IncidentDetailsViewModelTests
{
    private static AssignmentLine Line(AssignmentStatus status) => new() { TeamName = "Alpha Team", Status = status };

    private static IncidentDetailsViewModel Details(ReportStatus status, params AssignmentStatus[] teams) => new()
    {
        Status = status,
        Assignments = teams.Select(Line).ToList()
    };

    // ---------- can the dispatcher assign teams? ----------

    [Theory]
    [InlineData(ReportStatus.Submitted, false)]   // must be verified first
    [InlineData(ReportStatus.Verified, true)]
    [InlineData(ReportStatus.Dispatched, true)]
    [InlineData(ReportStatus.InProgress, true)]   // more help can be added
    [InlineData(ReportStatus.Resolved, false)]
    [InlineData(ReportStatus.FalseReport, false)]
    public void CanAssign_DependsOnTheReportStatus(ReportStatus status, bool expected)
    {
        Assert.Equal(expected, Details(status).CanAssign);
    }

    // ---------- teams done ----------

    [Fact]
    public void TeamsDone_CountsCompletedAndFalseReport_ButNotOpenTeams()
    {
        var details = Details(ReportStatus.InProgress,
            AssignmentStatus.Completed, AssignmentStatus.FalseReport,
            AssignmentStatus.EnRoute, AssignmentStatus.Assigned);

        Assert.Equal(2, details.TeamsDone);
    }

    // ---------- ready to resolve ----------

    [Fact]
    public void ReadyToResolve_WhenAllTeamsFinished_AndOneCompleted()
    {
        var details = Details(ReportStatus.InProgress, AssignmentStatus.Completed, AssignmentStatus.Completed);

        Assert.True(details.ReadyToResolve);
    }

    [Fact]
    public void ReadyToResolve_WhenMixOfCompletedAndFalseReport()
    {
        var details = Details(ReportStatus.InProgress, AssignmentStatus.Completed, AssignmentStatus.FalseReport);

        Assert.True(details.ReadyToResolve);
    }

    [Fact]
    public void NotReady_WhenAllTeamsCalledItFalse()
    {
        var details = Details(ReportStatus.InProgress, AssignmentStatus.FalseReport, AssignmentStatus.FalseReport);

        Assert.False(details.ReadyToResolve);
    }

    [Fact]
    public void NotReady_WhenOneTeamIsStillOnScene()
    {
        var details = Details(ReportStatus.InProgress, AssignmentStatus.Completed, AssignmentStatus.OnScene);

        Assert.False(details.ReadyToResolve);
    }

    [Fact]
    public void NotReady_WithNoAssignments()
    {
        Assert.False(Details(ReportStatus.InProgress).ReadyToResolve);
    }

    [Fact]
    public void NotReady_WhenTheReportIsAlreadyResolved()
    {
        var details = Details(ReportStatus.Resolved, AssignmentStatus.Completed);

        Assert.False(details.ReadyToResolve);
    }
}

public class IncidentFormatTests
{
    [Theory]
    [InlineData(ReportStatus.Submitted, "Unverified", "badge-warning")]
    [InlineData(ReportStatus.Verified, "Verified", "badge-info")]
    [InlineData(ReportStatus.Dispatched, "Dispatched", "badge-info")]
    [InlineData(ReportStatus.InProgress, "In progress", "badge-active")]
    [InlineData(ReportStatus.Resolved, "Resolved", "badge-neutral")]
    [InlineData(ReportStatus.FalseReport, "False report", "badge-neutral")]
    public void ReportStatus_HasLabelAndBadge(ReportStatus status, string label, string badge)
    {
        Assert.Equal(label, IncidentFormat.StatusLabel(status));
        Assert.Equal(badge, IncidentFormat.StatusBadge(status));
    }

    [Theory]
    [InlineData(AssignmentStatus.Assigned, "Assigned", "badge-info")]
    [InlineData(AssignmentStatus.EnRoute, "En route", "badge-active")]
    [InlineData(AssignmentStatus.OnScene, "On scene", "badge-active")]
    [InlineData(AssignmentStatus.Completed, "Completed", "badge-neutral")]
    [InlineData(AssignmentStatus.FalseReport, "False report", "badge-neutral")]
    public void AssignmentStatus_HasLabelAndBadge(AssignmentStatus status, string label, string badge)
    {
        Assert.Equal(label, IncidentFormat.AssignmentLabel(status));
        Assert.Equal(badge, IncidentFormat.AssignmentBadge(status));
    }

    [Theory]
    [InlineData(TeamAvailability.Available, "Available", "badge-active")]
    [InlineData(TeamAvailability.Busy, "Busy", "badge-warning")]
    [InlineData(TeamAvailability.Offline, "Offline", "badge-neutral")]
    public void TeamAvailability_HasLabelAndBadge(TeamAvailability availability, string label, string badge)
    {
        Assert.Equal(label, IncidentFormat.TeamLabel(availability));
        Assert.Equal(badge, IncidentFormat.TeamBadge(availability));
    }

    // ---------- "5 min ago" text ----------
    // Each time is nudged a little past the boundary so the tests can't flip while they run.

    [Fact]
    public void TimeAgo_UnderAMinute_SaysJustNow()
    {
        Assert.Equal("just now", IncidentFormat.TimeAgo(DateTime.UtcNow.AddSeconds(-10)));
    }

    [Fact]
    public void TimeAgo_Minutes()
    {
        Assert.Equal("5 min ago", IncidentFormat.TimeAgo(DateTime.UtcNow.AddMinutes(-5).AddSeconds(-5)));
    }

    [Fact]
    public void TimeAgo_Hours()
    {
        Assert.Equal("3 hr ago", IncidentFormat.TimeAgo(DateTime.UtcNow.AddHours(-3).AddMinutes(-1)));
    }

    [Fact]
    public void TimeAgo_Days()
    {
        Assert.Equal("2 d ago", IncidentFormat.TimeAgo(DateTime.UtcNow.AddDays(-2).AddHours(-1)));
    }
}
