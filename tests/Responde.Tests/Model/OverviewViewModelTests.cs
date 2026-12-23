using Responde.Models;

namespace Responde.Tests.Models;

public class OverviewViewModelTests
{
    [Fact]
    public void ActiveSub_ShowsHowManyCameInToday()
    {
        var model = new OverviewViewModel { ReceivedToday = 3 };

        Assert.Equal("+3 today", model.ActiveSub);
    }

    [Fact]
    public void AwaitingSub_SaysAllCaughtUp_WhenNothingIsWaiting()
    {
        var model = new OverviewViewModel { AwaitingVerification = 0 };

        Assert.Equal("All caught up", model.AwaitingSub);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void AwaitingSub_SaysNeedsReview_WhenTicketsAreWaiting(int waiting)
    {
        var model = new OverviewViewModel { AwaitingVerification = waiting };

        Assert.Equal("Needs review", model.AwaitingSub);
    }

    [Fact]
    public void TeamsSub_ShowsAvailableOutOfTotal()
    {
        var model = new OverviewViewModel { TeamsAvailable = 2, TeamsTotal = 3 };

        Assert.Equal("2 of 3 teams available", model.TeamsSub);
    }

    [Fact]
    public void ResolvedSub_WithNoResolvedTickets_HasNoAverage()
    {
        var model = new OverviewViewModel { ResolvedToday = 0, AvgResolutionMinutes = null };

        Assert.Equal("No resolved tickets yet", model.ResolvedSub);
    }

    [Fact]
    public void ResolvedSub_ShowsTheAverageMinutes()
    {
        var model = new OverviewViewModel { ResolvedToday = 2, AvgResolutionMinutes = 42 };

        Assert.Equal("Avg. 42 min", model.ResolvedSub);
    }
}
