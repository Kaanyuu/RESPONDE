using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Responde.Controllers;
using Responde.Data;
using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Controllers;

public class DispatcherControllerTests
{
    [Fact]
    public async Task Incidents_OrganizesReportsAndHidesOldClosedReports()
    {
        using var db = TestDb.Create();
        var type = AddEmergencyType(db);
        var now = DateTime.UtcNow;

        db.EmergencyReports.AddRange(
            NewReport(type, "RSP-SUB001", ReportStatus.Submitted, now.AddHours(-2)),
            NewReport(type, "RSP-VER001", ReportStatus.Verified, now.AddHours(-1)),
            NewReport(type, "RSP-RES001", ReportStatus.Resolved, now.AddDays(-1), now.AddHours(-1)),
            NewReport(type, "RSP-OLD001", ReportStatus.Resolved, now.AddDays(-3)));

        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(db).Incidents(null, null));
        var model = Assert.IsType<IncidentsBoardViewModel>(result.Model);

        Assert.Equal("RSP-SUB001",
            Assert.Single(model.Columns.Single(c => c.Css == "submitted").Cards).ReferenceCode);
        Assert.Equal("RSP-VER001",
            Assert.Single(model.Columns.Single(c => c.Css == "verified").Cards).ReferenceCode);
        Assert.Equal("RSP-RES001",
            Assert.Single(model.Columns.Single(c => c.Css == "closed").Cards).ReferenceCode);
    }

    [Fact]
    public async Task Verify_SubmittedReport_UpdatesStatusAndWritesAuditLog()
    {
        using var db = TestDb.Create();
        var type = AddEmergencyType(db);
        var report = NewReport(type, "RSP-VERIFY1", ReportStatus.Submitted, DateTime.UtcNow);
        db.EmergencyReports.Add(report);
        await db.SaveChangesAsync();

        var dispatcherId = Guid.NewGuid();
        var result = Assert.IsType<RedirectToActionResult>(
            await CreateController(db, dispatcherId).Verify(report.ReportId, "flood"));

        Assert.Equal("Incidents", result.ActionName);
        Assert.Equal(report.ReportId, result.RouteValues!["id"]);
        Assert.Equal("flood", result.RouteValues["q"]);
        Assert.Equal(ReportStatus.Verified, report.Status);

        var audit = await db.AuditLogs.SingleAsync();
        Assert.Equal(dispatcherId, audit.UserId);
        Assert.Equal("ReportVerified", audit.Action);
        Assert.Equal(report.ReportId.ToString(), audit.EntityId);
    }

    [Fact]
    public async Task Teams_ShowsAvailabilityAndActiveAssignments()
    {
        using var db = TestDb.Create();
        var type = AddEmergencyType(db);
        var availableTeam = new RescueTeam
        {
            TeamId = 10,
            TeamName = "Alpha",
            AvailabilityStatus = TeamAvailability.Available
        };
        var busyTeam = new RescueTeam
        {
            TeamId = 20,
            TeamName = "Bravo",
            AvailabilityStatus = TeamAvailability.Busy
        };
        db.RescueTeams.AddRange(availableTeam, busyTeam);

        db.RescueAssignments.Add(new RescueAssignment
        {
            Team = busyTeam,
            TeamId = busyTeam.TeamId,
            AssignmentStatus = AssignmentStatus.EnRoute,
            Report = NewReport(type, "RSP-ACTIVE1", ReportStatus.InProgress, DateTime.UtcNow)
        });
        db.RescueAssignments.Add(new RescueAssignment
        {
            Team = busyTeam,
            TeamId = busyTeam.TeamId,
            AssignmentStatus = AssignmentStatus.Completed,
            Report = NewReport(type, "RSP-DONE001", ReportStatus.Resolved, DateTime.UtcNow)
        });
        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(db).Teams());
        var model = Assert.IsType<TeamsViewModel>(result.Model);

        Assert.Equal(1, model.AvailableCount);
        Assert.Equal(1, model.BusyCount);

        var busyCard = model.Teams.Single(t => t.TeamName == "Bravo");
        Assert.Equal("RSP-ACTIVE1",
            Assert.Single(busyCard.ActiveAssignments).ReferenceCode);
    }

    [Fact]
    public async Task Overview_CountsIncidentsTeamsAndRecentResolutions()
    {
        using var db = TestDb.Create();
        var type = AddEmergencyType(db);
        var phOffset = TimeSpan.FromHours(8);
        var now = DateTime.SpecifyKind(
            (DateTime.UtcNow + phOffset).Date.AddHours(12) - phOffset,
            DateTimeKind.Utc);

        db.EmergencyReports.AddRange(
            NewReport(type, "RSP-SUB001", ReportStatus.Submitted, now),
            NewReport(type, "RSP-VER001", ReportStatus.Verified, now),
            NewReport(type, "RSP-RES001", ReportStatus.Resolved, now.AddMinutes(-45), now));

        db.RescueTeams.AddRange(
            new RescueTeam { TeamId = 10, TeamName = "Alpha", AvailabilityStatus = TeamAvailability.Available },
            new RescueTeam { TeamId = 20, TeamName = "Bravo", AvailabilityStatus = TeamAvailability.Busy },
            new RescueTeam { TeamId = 30, TeamName = "Charlie", AvailabilityStatus = TeamAvailability.Offline });

        await db.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(db).Overview());
        var model = Assert.IsType<OverviewViewModel>(result.Model);

        Assert.Equal(2, model.ActiveIncidents);
        Assert.Equal(1, model.AwaitingVerification);
        Assert.Equal(3, model.ReceivedToday);
        Assert.Equal(1, model.ResolvedToday);
        Assert.Equal(45, model.AvgResolutionMinutes);
        Assert.Equal(1, model.TeamsAvailable);
        Assert.Equal(1, model.TeamsDeployed);
        Assert.Equal(3, model.TeamsTotal);
    }

    private static DispatcherController CreateController(AppDbContext db, Guid? userId = null)
    {
        var http = new DefaultHttpContext();

        if (userId.HasValue)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()) },
                authenticationType: "test"));
        }

        var controller = new DispatcherController(db, NullLogger<DispatcherController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new TestTempDataProvider())
        };

        return controller;
    }

    private static EmergencyType AddEmergencyType(AppDbContext db)
    {
        var type = new EmergencyType { EmergencyTypeId = 10, Name = "Flood" };
        db.EmergencyTypes.Add(type);
        return type;
    }

    private static EmergencyReport NewReport(
        EmergencyType type,
        string referenceCode,
        ReportStatus status,
        DateTime createdAt,
        DateTime? updatedAt = null) =>
        new()
        {
            ReferenceCode = referenceCode,
            EmergencyTypeId = type.EmergencyTypeId,
            EmergencyType = type,
            IncidentLoc = "Test street",
            IncidentDescription = "Test incident",
            Status = status,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

    private sealed class TestTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) =>
            new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}