using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Responde.Controllers;
using Responde.Data;
using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Controllers;

public class ResponderControllerTests
{
    [Fact]
    public void Index_RedirectsToAssignments()
    {
        using var db = TestDb.Create();
        var controller = CreateController(db, Guid.NewGuid());

        var result = Assert.IsType<RedirectToActionResult>(controller.Index());

        Assert.Equal("Assignments", result.ActionName);
    }

    [Fact]
    public async Task Assignments_NoResponderProfile_ShowsNoTeam()
    {
        using var db = TestDb.Create();
        var controller = CreateController(db, Guid.NewGuid());

        var result = Assert.IsType<ViewResult>(await controller.Assignments());

        Assert.Equal("NoTeam", result.ViewName);
    }

    [Fact]
    public async Task Assignments_ListsOnlyOpenAssignmentsForResponderTeam()
    {
        using var db = TestDb.Create();
        var fixture = await SeedResponderAsync(db);

        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-OPEN01", AssignmentStatus.Assigned, DateTime.UtcNow);
        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-CLOSE1", AssignmentStatus.Completed, DateTime.UtcNow.AddMinutes(-1));
        AddAssignment(db, fixture.OtherTeam, fixture.EmergencyType, fixture.UserId,
            "RSP-OTHER1", AssignmentStatus.Assigned, DateTime.UtcNow.AddMinutes(-2));
        await db.SaveChangesAsync();

        var controller = CreateController(db, fixture.UserId);
        var result = Assert.IsType<ViewResult>(await controller.Assignments());
        var cards = Assert.IsAssignableFrom<List<ResponderTicketCard>>(result.Model);

        var card = Assert.Single(cards);
        Assert.Equal("RSP-OPEN01", card.ReferenceCode);
        Assert.True(card.IsNew);
        Assert.NotNull(controller.ViewData["Subtitle"]);
    }

    [Fact]
    public async Task History_ListsOnlyClosedAssignmentsForResponderTeam()
    {
        using var db = TestDb.Create();
        var fixture = await SeedResponderAsync(db);

        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-DONE01", AssignmentStatus.Completed, DateTime.UtcNow);
        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-FALSE1", AssignmentStatus.FalseReport, DateTime.UtcNow.AddMinutes(-1));
        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-OPEN01", AssignmentStatus.Assigned, DateTime.UtcNow.AddMinutes(-2));
        AddAssignment(db, fixture.OtherTeam, fixture.EmergencyType, fixture.UserId,
            "RSP-OTHER1", AssignmentStatus.Completed, DateTime.UtcNow.AddMinutes(-3));
        await db.SaveChangesAsync();

        var controller = CreateController(db, fixture.UserId);
        var result = Assert.IsType<ViewResult>(await controller.History());
        var cards = Assert.IsAssignableFrom<List<ResponderTicketCard>>(result.Model);

        Assert.Equal(
            new[] { "RSP-DONE01", "RSP-FALSE1" },
            cards.Select(card => card.ReferenceCode));
    }

    [Fact]
    public async Task NewAssignments_ReturnsOnlyUnacknowledgedAssignedTicketsForTeam()
    {
        using var db = TestDb.Create();
        var fixture = await SeedResponderAsync(db);

        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-NEW001", AssignmentStatus.Assigned, DateTime.UtcNow);
        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-ACK001", AssignmentStatus.Assigned, DateTime.UtcNow.AddMinutes(-1),
            acknowledged: true);
        AddAssignment(db, fixture.Team, fixture.EmergencyType, fixture.UserId,
            "RSP-DONE01", AssignmentStatus.Completed, DateTime.UtcNow.AddMinutes(-2));
        AddAssignment(db, fixture.OtherTeam, fixture.EmergencyType, fixture.UserId,
            "RSP-OTHER1", AssignmentStatus.Assigned, DateTime.UtcNow.AddMinutes(-3));
        await db.SaveChangesAsync();

        var controller = CreateController(db, fixture.UserId);
        var result = Assert.IsType<JsonResult>(await controller.NewAssignments());
        var rows = JsonSerializer.SerializeToElement(result.Value);

        Assert.Equal(1, rows.GetArrayLength());
        Assert.Equal("RSP-NEW001", rows[0].GetProperty("referenceCode").GetString());
    }

    private static ResponderController CreateController(AppDbContext db, Guid userId)
    {
        var controller = new ResponderController(
            db, NullLogger<ResponderController>.Instance);

        var identity = new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, userId.ToString()) },
            authenticationType: "test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };

        return controller;
    }

    private static async Task<Fixture> SeedResponderAsync(AppDbContext db)
    {
        var userId = Guid.NewGuid();
        var team = new RescueTeam { TeamId = 10, TeamName = "Alpha Team" };
        var otherTeam = new RescueTeam { TeamId = 20, TeamName = "Bravo Team" };
        var emergencyType = new EmergencyType
        {
            EmergencyTypeId = 10,
            Name = "Flood"
        };

        db.Users.Add(new IdentityUser<Guid>
        {
            Id = userId,
            UserName = "responder@test.com",
            NormalizedUserName = "RESPONDER@TEST.COM"
        });
        db.RescueTeams.AddRange(team, otherTeam);
        db.EmergencyTypes.Add(emergencyType);
        db.UserProfiles.Add(new UserProfile
        {
            UserId = userId,
            FullName = "Test Responder",
            Role = UserRole.Responder,
            TeamId = team.TeamId,
            Team = team
        });

        await db.SaveChangesAsync();
        return new Fixture(userId, team, otherTeam, emergencyType);
    }

    private static void AddAssignment(
        AppDbContext db,
        RescueTeam team,
        EmergencyType emergencyType,
        Guid userId,
        string referenceCode,
        AssignmentStatus status,
        DateTime assignedAt,
        bool acknowledged = false)
    {
        db.RescueAssignments.Add(new RescueAssignment
        {
            TeamId = team.TeamId,
            Team = team,
            AssignedBy = userId,
            AssignedAt = assignedAt,
            AcknowledgedAt = acknowledged ? assignedAt : null,
            AssignmentStatus = status,
            Report = new EmergencyReport
            {
                ReferenceCode = referenceCode,
                EmergencyTypeId = emergencyType.EmergencyTypeId,
                EmergencyType = emergencyType,
                IncidentLoc = "Test street",
                IncidentDescription = "Test incident"
            },
            Updates =
            {
                new OperationUpdate
                {
                    UpdatedBy = userId,
                    OperationStatus = status,
                    UpdatedAt = assignedAt
                }
            }
        });
    }

    private sealed record Fixture(
        Guid UserId,
        RescueTeam Team,
        RescueTeam OtherTeam,
        EmergencyType EmergencyType);
}