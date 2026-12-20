using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

[Authorize(Roles = "Responder")]
public class ResponderController : Controller
{
    private readonly AppDbContext _db;
    private readonly ILogger<ResponderController> _logger;

    public ResponderController(AppDbContext db, ILogger<ResponderController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(Assignments));

    // =====================================================================
    //  ASSIGNMENTS
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Assignments()
    {
        var ctx = await GetContextAsync();
        if (ctx is null) return View("NoTeam");
        var teamId = ctx.Value.TeamId;
        await SetHeaderAsync(teamId);

        var cards = await _db.RescueAssignments.AsNoTracking()
            .Where(a => a.TeamId == teamId
                     && a.AssignmentStatus != AssignmentStatus.Completed
                     && a.AssignmentStatus != AssignmentStatus.FalseReport)
            .OrderByDescending(a => a.AssignedAt)
            .Select(a => new ResponderTicketCard
            {
                AssignmentId = a.AssignmentId,
                ReferenceCode = a.Report!.ReferenceCode,
                EmergencyType = a.Report.EmergencyType!.Name,
                Location = a.Report.IncidentLoc,
                Status = a.AssignmentStatus,
                AssignedAt = a.AssignedAt,
                IsNew = a.AcknowledgedAt == null
            })
            .ToListAsync();

        return View(cards);
    }

    // =====================================================================
    //  HISTORY
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> History()
    {
        var ctx = await GetContextAsync();
        if (ctx is null) return View("NoTeam");
        var teamId = ctx.Value.TeamId;
        await SetHeaderAsync(teamId);

        var cards = await _db.RescueAssignments.AsNoTracking()
            .Where(a => a.TeamId == teamId
                     && (a.AssignmentStatus == AssignmentStatus.Completed
                      || a.AssignmentStatus == AssignmentStatus.FalseReport))
            .OrderByDescending(a => a.Updates.Max(u => (DateTime?)u.UpdatedAt))
            .Take(50)
            .Select(a => new ResponderTicketCard
            {
                AssignmentId = a.AssignmentId,
                ReferenceCode = a.Report!.ReferenceCode,
                EmergencyType = a.Report.EmergencyType!.Name,
                Location = a.Report.IncidentLoc,
                Status = a.AssignmentStatus,
                AssignedAt = a.AssignedAt,
                ClosedAt = a.Updates.Max(u => (DateTime?)u.UpdatedAt)
            })
            .ToListAsync();

        return View(cards);
    }

    // =====================================================================
    //  TICKET PAGE
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Assignment(int id)
    {
        var ctx = await GetContextAsync();
        if (ctx is null) return View("NoTeam");
        var teamId = ctx.Value.TeamId;
        await SetHeaderAsync(teamId);

        var now = (DateTime?)DateTime.UtcNow;
        await _db.RescueAssignments
            .Where(a => a.AssignmentId == id && a.TeamId == teamId && a.AcknowledgedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AcknowledgedAt, now));

    
        var d = await _db.RescueAssignments.AsNoTracking()
            .Where(a => a.AssignmentId == id && a.TeamId == teamId)
            .Select(a => new ResponderTicketDetails
            {
                AssignmentId = a.AssignmentId,
                ReferenceCode = a.Report!.ReferenceCode,
                EmergencyType = a.Report.EmergencyType!.Name,
                IncidentLoc = a.Report.IncidentLoc,
                IncidentDescription = a.Report.IncidentDescription,
                ReporterName = a.Report.ReporterName,
                ContactNumber = a.Report.ContactNumber,
                ReportCreatedAt = a.Report.CreatedAt,
                AssignedAt = a.AssignedAt,
                Status = a.AssignmentStatus,
                TeamName = a.Team!.TeamName,
                Updates = a.Updates.OrderBy(u => u.UpdatedAt)
                    .Select(u => new UpdateLine { Status = u.OperationStatus, Notes = u.UpdateNotes, At = u.UpdatedAt })
                    .ToList(),
                OtherTeams = a.Report.Assignments.Where(x => x.AssignmentId != id)
                    .Select(x => new OtherTeamLine { TeamName = x.Team!.TeamName, Status = x.AssignmentStatus })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (d is null) return NotFound();

        d.Timeline = BuildTimeline(d);
        return View(d);
    }

    // =====================================================================
    //  UPDATE STATUS
    // =====================================================================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, AssignmentStatus status, string? notes)
    {
        var ctx = await GetContextAsync();
        if (ctx is null) return Forbid();
        var (userId, teamId) = ctx.Value;

        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (notes is { Length: > 1000 }) notes = notes[..1000];

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var a = await _db.RescueAssignments
                .Include(x => x.Report)
                .Include(x => x.Team)
                .FirstOrDefaultAsync(x => x.AssignmentId == id && x.TeamId == teamId);
            if (a is null) return NotFound();

            var previous = a.AssignmentStatus;

            if (!IsAllowed(previous, status))
            {
                TempData["FlashError"] = "That update isn't available for this ticket anymore. Someone on your team may have already changed it.";
                return RedirectToAction(nameof(Assignment), new { id });
            }

            // Guard
            var changed = await _db.RescueAssignments
                .Where(x => x.AssignmentId == id && x.AssignmentStatus == previous)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.AssignmentStatus, status));

            if (changed == 0)
            {
                await tx.RollbackAsync();
                TempData["FlashError"] = "This ticket was just updated by someone on your team. Please review it and try again.";
                return RedirectToAction(nameof(Assignment), new { id });
            }

            // Audit log and operation update are created 
            _db.OperationUpdates.Add(new OperationUpdate
            {
                AssignmentId = id,
                UpdatedBy = userId,
                OperationStatus = status,
                UpdateNotes = notes
            });

            var report = a.Report!;
            report.UpdatedAt = DateTime.UtcNow; // Tracker

            if (status is AssignmentStatus.EnRoute or AssignmentStatus.OnScene
                && report.Status == ReportStatus.Dispatched)
            {
                report.Status = ReportStatus.InProgress;
            }

            var closing = status is AssignmentStatus.Completed or AssignmentStatus.FalseReport;
            if (closing)
            {
                var othersStillOpen = await _db.RescueAssignments.AnyAsync(x =>
                    x.ReportId == a.ReportId && x.AssignmentId != id
                    && x.AssignmentStatus != AssignmentStatus.Completed
                    && x.AssignmentStatus != AssignmentStatus.FalseReport);

                if (!othersStillOpen)
                {
                    var anyCompleted = status == AssignmentStatus.Completed
                        || await _db.RescueAssignments.AnyAsync(x =>
                            x.ReportId == a.ReportId && x.AssignmentId != id
                            && x.AssignmentStatus == AssignmentStatus.Completed);

                    if (!anyCompleted) report.Status = ReportStatus.FalseReport;
                }

                // Free the team (unless it still has another open ticket or was set Offline)
                var teamHasOtherOpen = await _db.RescueAssignments.AnyAsync(x =>
                    x.TeamId == a.TeamId && x.AssignmentId != id
                    && x.AssignmentStatus != AssignmentStatus.Completed
                    && x.AssignmentStatus != AssignmentStatus.FalseReport);

                if (!teamHasOtherOpen && a.Team!.AvailabilityStatus == TeamAvailability.Busy)
                    a.Team.AvailabilityStatus = TeamAvailability.Available;
            }

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                Action = "AssignmentStatusChanged",
                EntityName = nameof(RescueAssignment),
                EntityId = id.ToString(),
                Details = $"{report.ReferenceCode}: {a.Team!.TeamName} {previous} -> {status}"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            if (status == AssignmentStatus.Completed)
            {
                TempData["Flash"] = $"{report.ReferenceCode} marked completed. The dispatcher will confirm the resolution.";
                return RedirectToAction(nameof(Assignments));
            }
            if (status == AssignmentStatus.FalseReport)
            {
                TempData["Flash"] = $"{report.ReferenceCode} marked as a false report.";
                return RedirectToAction(nameof(Assignments));
            }

            TempData["Flash"] = $"Status updated: {IncidentFormat.AssignmentLabel(status)}.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update assignment {AssignmentId}", id);
            TempData["FlashError"] = "Could not save the update. Please try again.";
        }

        return RedirectToAction(nameof(Assignment), new { id });
    }

    // =====================================================================
    //  ALERT MODAL
    // =====================================================================
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> NewAssignments()
    {
        var ctx = await GetContextAsync();
        if (ctx is null) return Json(Array.Empty<object>());
        var teamId = ctx.Value.TeamId;

        var list = await _db.RescueAssignments.AsNoTracking()
            .Where(a => a.TeamId == teamId
                     && a.AcknowledgedAt == null
                     && a.AssignmentStatus == AssignmentStatus.Assigned)
            .OrderBy(a => a.AssignedAt)
            .Select(a => new
            {
                id = a.AssignmentId,
                referenceCode = a.Report!.ReferenceCode,
                emergencyType = a.Report.EmergencyType!.Name,
                location = a.Report.IncidentLoc,
                description = a.Report.IncidentDescription,
                reporterName = a.Report.ReporterName,
                contactNumber = a.Report.ContactNumber
            })
            .ToListAsync();

        return Json(list);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Acknowledge(int id)
    {
        var ctx = await GetContextAsync();
        if (ctx is null) return Forbid();
        var teamId = ctx.Value.TeamId;

        var now = (DateTime?)DateTime.UtcNow;
        await _db.RescueAssignments
            .Where(a => a.AssignmentId == id && a.TeamId == teamId && a.AcknowledgedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.AcknowledgedAt, now));

        return NoContent();
    }

    // ---------- helpers ----------

    // user and rescue team context for the signed-in responder, or null if not found
    private async Task<(Guid UserId, int TeamId)?> GetContextAsync()
    {
        if (!Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)) return null;

        var teamId = await _db.UserProfiles.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => p.TeamId)
            .FirstOrDefaultAsync();

        return teamId is int t ? (userId, t) : null;
    }

    private async Task SetHeaderAsync(int teamId)
    {
        var team = await _db.RescueTeams.AsNoTracking()
            .Where(t => t.TeamId == teamId)
            .Select(t => new { t.TeamName, t.AvailabilityStatus })
            .FirstOrDefaultAsync();

        if (team is not null)
            ViewData["Subtitle"] = $"{team.TeamName} · {IncidentFormat.TeamLabel(team.AvailabilityStatus)}";
    }

    private static bool IsAllowed(AssignmentStatus from, AssignmentStatus to) => (from, to) switch
    {
        (AssignmentStatus.Assigned, AssignmentStatus.EnRoute) => true,
        (AssignmentStatus.EnRoute, AssignmentStatus.OnScene) => true,
        (AssignmentStatus.OnScene, AssignmentStatus.Completed) => true,
        (AssignmentStatus.Assigned, AssignmentStatus.FalseReport) => true,
        (AssignmentStatus.EnRoute, AssignmentStatus.FalseReport) => true,
        (AssignmentStatus.OnScene, AssignmentStatus.FalseReport) => true,
        _ => false
    };

    private static List<TimelineItem> BuildTimeline(ResponderTicketDetails d)
    {
        var items = new List<TimelineItem>
        {
            new(d.ReportCreatedAt, "Report submitted", null, true),
            new(d.AssignedAt, "Assigned to your team", null, true)
        };

        foreach (var u in d.Updates)
            items.Add(new TimelineItem(u.At, IncidentFormat.AssignmentLabel(u.Status), u.Notes, true));

        if (d.IsActive)
            items.Add(new TimelineItem(null, "Awaiting your update", null, false));

        return items;
    }
}