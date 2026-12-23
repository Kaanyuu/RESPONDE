using Responde.Models;

namespace Responde.Tests.Models;

public class TeamsViewModelTests
{
    private static TeamCardViewModel Team(TeamAvailability availability) => new() { Availability = availability };

    [Fact]
    public void Counts_SplitTeamsByAvailability()
    {
        var model = new TeamsViewModel
        {
            Teams = new List<TeamCardViewModel>
            {
                Team(TeamAvailability.Available), Team(TeamAvailability.Available),
                Team(TeamAvailability.Busy),
                Team(TeamAvailability.Offline)
            }
        };

        Assert.Equal(2, model.AvailableCount);
        Assert.Equal(1, model.BusyCount);
        Assert.Equal(1, model.OfflineCount);
    }

    [Fact]
    public void Counts_AreZero_WhenThereAreNoTeams()
    {
        var model = new TeamsViewModel();

        Assert.Equal(0, model.AvailableCount);
        Assert.Equal(0, model.BusyCount);
        Assert.Equal(0, model.OfflineCount);
    }
}
