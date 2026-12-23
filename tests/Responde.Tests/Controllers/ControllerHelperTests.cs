using Responde.Controllers;
using Responde.Models;
using Responde.Tests.TestHelpers;
using Responde.ViewComponents;

namespace Responde.Tests.Controllers;

public class ControllerHelperTests
{
    // ---------- ReportController.NormalizeCode ----------
    [Theory]
    [InlineData("k7m2qx")]
    [InlineData("RSP K7M2QX")]
    [InlineData("rsp-k7m2qx")]
    [InlineData("  RSPK7M2QX  ")]
    public void NormalizeCode_ReturnsStandardFormat(string input) =>
        Assert.Equal("RSP-K7M2QX",
            PrivateMethod.Invoke<string>(typeof(ReportController), "NormalizeCode", input));

    // ---------- HomeController.GenerateReferenceCode ----------
    [Fact]
    public void GenerateReferenceCode_HasPrefixAndSixCharacters()
    {
        var code = PrivateMethod.Invoke<string>(typeof(HomeController), "GenerateReferenceCode");

        Assert.Matches("^RSP-[A-Z0-9]{6}$", code);
    }

    // ---------- Shorten (Account and Dispatcher) ----------
    [Theory]
    [InlineData(typeof(AccountController))]
    [InlineData(typeof(DispatcherController))]
    public void Shorten_KeepsTextUpTo60Characters(Type controller)
    {
        var text = new string('a', 60);

        Assert.Equal(text, PrivateMethod.Invoke<string>(controller, "Shorten", text));
    }

    [Theory]
    [InlineData(typeof(AccountController))]
    [InlineData(typeof(DispatcherController))]
    public void Shorten_CutsLongerTextAndAddsDots(Type controller)
    {
        var result = PrivateMethod.Invoke<string>(controller, "Shorten", new string('a', 61));

        Assert.Equal(new string('a', 60) + "...", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void DispatcherShorten_MarksMissingText(string? input) =>
        Assert.Equal("(empty)",
            PrivateMethod.Invoke<string>(typeof(DispatcherController), "Shorten", (object?)input));

    // ---------- DispatcherController.IsClosed ----------
    [Theory]
    [InlineData(ReportStatus.Submitted, false)]
    [InlineData(ReportStatus.Verified, false)]
    [InlineData(ReportStatus.Dispatched, false)]
    [InlineData(ReportStatus.InProgress, false)]
    [InlineData(ReportStatus.Resolved, true)]
    [InlineData(ReportStatus.FalseReport, true)]
    public void IsClosed_OnlyForResolvedOrFalseReport(ReportStatus status, bool expected) =>
        Assert.Equal(expected,
            PrivateMethod.Invoke<bool>(typeof(DispatcherController), "IsClosed", status));

    // ---------- ResponderController.IsAllowed ----------
    [Fact]
    public void IsAllowed_PermitsOnlyTheDefinedTransitions()
    {
        var allowed = new HashSet<(AssignmentStatus, AssignmentStatus)>
        {
            (AssignmentStatus.Assigned, AssignmentStatus.EnRoute),
            (AssignmentStatus.EnRoute, AssignmentStatus.OnScene),
            (AssignmentStatus.OnScene, AssignmentStatus.Completed),
            (AssignmentStatus.Assigned, AssignmentStatus.FalseReport),
            (AssignmentStatus.EnRoute, AssignmentStatus.FalseReport),
            (AssignmentStatus.OnScene, AssignmentStatus.FalseReport)
        };

        foreach (var from in Enum.GetValues<AssignmentStatus>())
        foreach (var to in Enum.GetValues<AssignmentStatus>())
        {
            var actual = PrivateMethod.Invoke<bool>(typeof(ResponderController), "IsAllowed", from, to);

            Assert.True(allowed.Contains((from, to)) == actual, $"{from} -> {to} returned {actual}");
        }
    }

    // ---------- ResponderController.BuildTimeline ----------
    [Theory]
    [InlineData(AssignmentStatus.Assigned, true)]
    [InlineData(AssignmentStatus.Completed, false)]
    public void BuildTimeline_AddsPendingStepOnlyWhenActive(AssignmentStatus status, bool pending)
    {
        var details = new ResponderTicketDetails
        {
            Status = status,
            ReportCreatedAt = new DateTime(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc),
            AssignedAt = new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc)
        };

        var items = PrivateMethod.Invoke<List<TimelineItem>>(typeof(ResponderController), "BuildTimeline", details);

        Assert.Equal("Report submitted", items[0].Title);
        Assert.Equal("Assigned to your team", items[1].Title);
        Assert.Equal(pending ? 3 : 2, items.Count);
        Assert.Equal(pending, items.Any(i => !i.Done));
    }

    [Fact]
    public void BuildTimeline_IncludesUpdateNotes()
    {
        var details = new ResponderTicketDetails
        {
            Status = AssignmentStatus.Completed,
            Updates = { new UpdateLine { Status = AssignmentStatus.Completed, Notes = "All safe" } }
        };

        var items = PrivateMethod.Invoke<List<TimelineItem>>(typeof(ResponderController), "BuildTimeline", details);

        Assert.Equal("All safe", items[^1].Notes);
    }

    // ---------- StaffChipViewComponent.GetInitials ----------
    [Theory]
    [InlineData("", "?")]
    [InlineData("   ", "?")]
    [InlineData("carl", "C")]
    [InlineData("carl reboquio", "CR")]
    [InlineData("James Rafael Mendiola", "JM")]
    public void GetInitials_UsesFirstAndLastName(string name, string expected) =>
        Assert.Equal(expected,
            PrivateMethod.Invoke<string>(typeof(StaffChipViewComponent), "GetInitials", name));
}