using Responde.Models;

namespace Responde.Tests.Models;

public class ResponderTicketDetailsTests
{
    // ---------- is the ticket still open for the team? ----------

    [Theory]
    [InlineData(AssignmentStatus.Assigned, true)]
    [InlineData(AssignmentStatus.EnRoute, true)]
    [InlineData(AssignmentStatus.OnScene, true)]
    [InlineData(AssignmentStatus.Completed, false)]
    [InlineData(AssignmentStatus.FalseReport, false)]
    public void IsActive_OnlyForOpenStatuses(AssignmentStatus status, bool expected)
    {
        Assert.Equal(expected, new ResponderTicketDetails { Status = status }.IsActive);
    }

    // ---------- which button comes next? ----------

    [Theory]
    [InlineData(AssignmentStatus.Assigned, AssignmentStatus.EnRoute, "Start response (en route)")]
    [InlineData(AssignmentStatus.EnRoute, AssignmentStatus.OnScene, "Arrived on scene")]
    [InlineData(AssignmentStatus.OnScene, AssignmentStatus.Completed, "Mark completed")]
    public void NextStep_FollowsTheWorkflowInOrder(AssignmentStatus current, AssignmentStatus next, string label)
    {
        var details = new ResponderTicketDetails { Status = current };

        Assert.Equal(next, details.NextStatus);
        Assert.Equal(label, details.NextLabel);
    }

    [Theory]
    [InlineData(AssignmentStatus.Completed)]
    [InlineData(AssignmentStatus.FalseReport)]
    public void ClosedTickets_HaveNoNextStep(AssignmentStatus status)
    {
        var details = new ResponderTicketDetails { Status = status };

        Assert.Null(details.NextStatus);
        Assert.Equal(string.Empty, details.NextLabel);
    }
}

public class ResponderFormatTests
{
    [Fact]
    public void When_ForAnotherDay_ShowsDateAndPhilippineTime()
    {
        // 02:30 UTC is 10:30 AM in the Philippines
        var utc = new DateTime(2020, 1, 15, 2, 30, 0, DateTimeKind.Utc);

        Assert.Equal("Jan 15, 10:30 AM", ResponderFormat.When(utc));
    }

    [Fact]
    public void When_ForToday_ShowsOnlyTheTime()
    {
        var result = ResponderFormat.When(DateTime.UtcNow);

        Assert.DoesNotContain(",", result);          // no date part
        Assert.EndsWith("M", result);                // AM or PM
    }
}
