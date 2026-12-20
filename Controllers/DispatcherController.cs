using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

[Authorize(Roles = "Dispatcher")]
public class DispatcherController : Controller
{
    private readonly AppDbContext _db;
    private readonly ILogger<DispatcherController> _logger;

    public DispatcherController(AppDbContext db, ILogger<DispatcherController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // =====================================================================
    //  INCIDENTS BOARD 
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Incidents(int? id, string? q)
    {
        q = q?.Trim();
        if (q is { Length: > 100 }) q = q[..100];

        var cutoff = DateTime.UtcNow.AddHours(-24);
        var query = _db.EmergencyReports.AsNoTracking()
            .Where(r => (r.Status != ReportStatus.Resolved && r.Status != ReportStatus.FalseReport)
                        || (r.UpdatedAt ?? r.CreatedAt) >= cutoff);

        if (!string.IsNullOrEmpty(q))
        {
            var pattern = "%" + q.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(r => EF.Functions.ILike(r.ReferenceCode, pattern)
                                  || EF.Functions.ILike(r.IncidentLoc, pattern));
        }

        var cards = await query
            .Select(r => new IncidentCardViewModel
            {
                ReportId = r.ReportId,
                ReferenceCode = r.ReferenceCode,
                EmergencyType = r.EmergencyType!.Name,
                Location = r.IncidentLoc,
                Status = r.Status,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                TeamsTotal = r.Assignments.Count(),
                TeamsDone = r.Assignments.Count(a => a.AssignmentStatus == AssignmentStatus.Completed
                                                  || a.AssignmentStatus == AssignmentStatus.FalseReport),
                HasCompleted = r.Assignments.Any(a => a.AssignmentStatus == AssignmentStatus.Completed)
            })
            .ToListAsync();

        var columns = new List<BoardColumn>
        {
            new() { Title = "Awaiting verification", Css = "submitted", Statuses = new[] { ReportStatus.Submitted }, OldestFirst = true },
            new() { Title = "Verified", Css = "verified", Statuses = new[] { ReportStatus.Verified }, OldestFirst = true },
            new() { Title = "Dispatched", Css = "dispatched", Statuses = new[] { ReportStatus.Dispatched } },
            new() { Title = "In progress", Css = "progress", Statuses = new[] { ReportStatus.InProgress } },
            new() { Title = "Closed (24 h)", Css = "closed", Statuses = new[] { ReportStatus.Resolved, ReportStatus.FalseReport } }
        };

        foreach (var col in columns)
        {
            var inColumn = cards.Where(c => col.Statuses.Contains(c.Status));
            IEnumerable<IncidentCardViewModel> ordered = col.OldestFirst
                ? inColumn.OrderBy(c => c.CreatedAt)
                : col.Css == "progress"
                    ? inColumn.OrderByDescending(c => c.ReadyToResolve).ThenByDescending(c => c.UpdatedAt ?? c.CreatedAt)
                    : inColumn.OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt);
            col.Cards = ordered.ToList();
        }

        IncidentDetailsViewModel? selected = null;
        var availableTeams = new List<TeamOption>();

        if (id.HasValue)
        {
            selected = await _db.EmergencyReports.AsNoTracking()
                .Where(r => r.ReportId == id.Value)
                .Select(r => new IncidentDetailsViewModel
                {
                    ReportId = r.ReportId,
                    ReferenceCode = r.ReferenceCode,
                    EmergencyType = r.EmergencyType!.Name,
                    Status = r.Status,
                    IncidentLoc = r.IncidentLoc,
                    IncidentDescription = r.IncidentDescription,
                    ReporterName = r.ReporterName,
                    ContactNumber = r.ContactNumber,
                    CreatedAt = r.CreatedAt,
                    UpdatedAt = r.UpdatedAt,
                    Assignments = r.Assignments
                        .Select(a => new AssignmentLine { TeamName = a.Team!.TeamName, Status = a.AssignmentStatus })
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (selected is { CanAssign: true })
            {
                var reportId = selected.ReportId;
                availableTeams = await _db.RescueTeams.AsNoTracking()
                    .Where(t => t.AvailabilityStatus == TeamAvailability.Available
                                && !t.Assignments.Any(a => a.ReportId == reportId))
                    .OrderBy(t => t.TeamName)
                    .Select(t => new TeamOption { TeamId = t.TeamId, TeamName = t.TeamName, TeamDescription = t.TeamDescription })
                    .ToListAsync();
            }
        }

        return View(new IncidentsBoardViewModel
        {
            Columns = columns,
            Selected = selected,
            SelectedId = id,
            Query = q,
            AvailableTeams = availableTeams
        });
    }

    // =====================================================================
    //  VERIFYING A REPORT
    // =====================================================================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Verify(int id, string? q)
    {
        var report = await _db.EmergencyReports.FirstOrDefaultAsync(r => r.ReportId == id);
        if (report is null) return NotFound();

        if (report.Status != ReportStatus.Submitted)
        {
            TempData["FlashError"] = $"{report.ReferenceCode} was already processed by someone else.";
            return RedirectToAction(nameof(Incidents), new { id, q });
        }

        report.Status = ReportStatus.Verified;
        report.UpdatedAt = DateTime.UtcNow;

        //Record Dispatcher to the Ticket Audit Log
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId(),
            Action = "ReportVerified",
            EntityName = nameof(EmergencyReport),
            EntityId = report.ReportId.ToString(),
            Details = $"{report.ReferenceCode} verified"
        });

        try
        {
            await _db.SaveChangesAsync();
            TempData["Flash"] = $"{report.ReferenceCode} verified. It is now ready for rescue team assignment.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to verify report {ReportId}", id);
            TempData["FlashError"] = "Could not verify the report. Please try again.";
        }

        return RedirectToAction(nameof(Incidents), new { id, q });
    }

    // =====================================================================
    //  ASSIGNING TEAMS
    // =====================================================================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(int id, int[]? teamIds, string? q)
    {
        var ids = (teamIds ?? Array.Empty<int>()).Distinct().ToArray();

        if (ids.Length == 0)
        {
            TempData["FlashError"] = "Select at least one rescue team.";
            return RedirectToAction(nameof(Incidents), new { id, q });
        }

        if (CurrentUserId() is not Guid dispatcherId) return Forbid();

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var report = await _db.EmergencyReports.FirstOrDefaultAsync(r => r.ReportId == id);
            if (report is null) return NotFound();

            if (report.Status is not (ReportStatus.Verified or ReportStatus.Dispatched or ReportStatus.InProgress))
            {
                TempData["FlashError"] = $"{report.ReferenceCode} must be verified before teams can be assigned.";
                return RedirectToAction(nameof(Incidents), new { id, q });
            }

            if (await _db.RescueAssignments.AnyAsync(a => a.ReportId == id && ids.Contains(a.TeamId)))
            {
                TempData["FlashError"] = "One of the selected teams is already assigned to this ticket.";
                return RedirectToAction(nameof(Incidents), new { id, q });
            }

            // Claim the teams: only rows that are STILL Available are switched to Busy.
            // If two dispatchers pick the same team at the same moment, only one of them wins.
            var claimed = await _db.RescueTeams
                .Where(t => ids.Contains(t.TeamId) && t.AvailabilityStatus == TeamAvailability.Available)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.AvailabilityStatus, TeamAvailability.Busy));

            if (claimed != ids.Length)
            {
                await tx.RollbackAsync();
                TempData["FlashError"] = "One or more selected teams are no longer available. Please review the list and try again.";
                return RedirectToAction(nameof(Incidents), new { id, q });
            }

            var teamNames = await _db.RescueTeams.AsNoTracking()
                .Where(t => ids.Contains(t.TeamId))
                .OrderBy(t => t.TeamName)
                .Select(t => t.TeamName)
                .ToListAsync();

            // A separate assignment record per team (FSD AC-011)
            foreach (var teamId in ids)
            {
                _db.RescueAssignments.Add(new RescueAssignment
                {
                    ReportId = id,
                    TeamId = teamId,
                    AssignedBy = dispatcherId,
                    AssignmentStatus = AssignmentStatus.Assigned
                });
            }

            if (report.Status == ReportStatus.Verified)
                report.Status = ReportStatus.Dispatched;
            report.UpdatedAt = DateTime.UtcNow;

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = dispatcherId,
                Action = "TeamsAssigned",
                EntityName = nameof(EmergencyReport),
                EntityId = report.ReportId.ToString(),
                Details = $"{report.ReferenceCode} assigned to {string.Join(", ", teamNames)}"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Flash"] = $"{string.Join(", ", teamNames)} assigned to {report.ReferenceCode} and marked Busy.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to assign teams to report {ReportId}", id);
            TempData["FlashError"] = "Could not assign the selected teams. Please try again.";
        }

        return RedirectToAction(nameof(Incidents), new { id, q });
    }

    // =====================================================================
    //  RESOLVE
    // =====================================================================
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(int id, string? notes, string? q)
    {
        notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (notes is { Length: > 500 }) notes = notes[..500];

        var info = await _db.EmergencyReports.AsNoTracking()
            .Where(r => r.ReportId == id)
            .Select(r => new
            {
                r.ReferenceCode,
                r.Status,
                Open = r.Assignments.Count(a => a.AssignmentStatus != AssignmentStatus.Completed
                                             && a.AssignmentStatus != AssignmentStatus.FalseReport),
                Completed = r.Assignments.Count(a => a.AssignmentStatus == AssignmentStatus.Completed)
            })
            .FirstOrDefaultAsync();

        if (info is null) return NotFound();

        if (info.Status is ReportStatus.Resolved or ReportStatus.FalseReport)
        {
            TempData["FlashError"] = $"{info.ReferenceCode} is already closed.";
            return RedirectToAction(nameof(Incidents), new { id, q });
        }

        if (info.Open > 0)
        {
            TempData["FlashError"] = $"{info.ReferenceCode} still has {info.Open} {(info.Open == 1 ? "team" : "teams")} working. It can be resolved once every team has finished.";
            return RedirectToAction(nameof(Incidents), new { id, q });
        }

        if (info.Status != ReportStatus.InProgress || info.Completed == 0)
        {
            TempData["FlashError"] = $"{info.ReferenceCode} isn't ready to resolve yet.";
            return RedirectToAction(nameof(Incidents), new { id, q });
        }

        var now = (DateTime?)DateTime.UtcNow;

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var updated = await _db.EmergencyReports
                .Where(r => r.ReportId == id
                         && r.Status == ReportStatus.InProgress
                         && !r.Assignments.Any(a => a.AssignmentStatus != AssignmentStatus.Completed
                                                 && a.AssignmentStatus != AssignmentStatus.FalseReport)
                         && r.Assignments.Any(a => a.AssignmentStatus == AssignmentStatus.Completed))
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ReportStatus.Resolved)
                    .SetProperty(r => r.UpdatedAt, now));

            if (updated == 0)
            {
                await tx.RollbackAsync();
                TempData["FlashError"] = $"{info.ReferenceCode} changed just now and can no longer be resolved. Please review it.";
                return RedirectToAction(nameof(Incidents), new { id, q });
            }

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserId(),
                Action = "ReportResolved",
                EntityName = nameof(EmergencyReport),
                EntityId = id.ToString(),
                Details = notes is null
                    ? $"{info.ReferenceCode} resolved"
                    : $"{info.ReferenceCode} resolved. Note: {notes}"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Flash"] = $"{info.ReferenceCode} confirmed as resolved.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to resolve report {ReportId}", id);
            TempData["FlashError"] = "Could not resolve the ticket. Please try again.";
        }

        return RedirectToAction(nameof(Incidents), new { id, q });
    }

    // =====================================================================
    //  RESCUE TEAMS  /Dispatcher/Teams
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Teams()
    {
        var teams = await _db.RescueTeams.AsNoTracking()
            .OrderBy(t => t.TeamName)
            .Select(t => new TeamCardViewModel
            {
                TeamId = t.TeamId,
                TeamName = t.TeamName,
                TeamDescription = t.TeamDescription,
                Availability = t.AvailabilityStatus,
                MemberCount = t.Members.Count,
                ActiveAssignments = t.Assignments
                    .Where(a => a.AssignmentStatus != AssignmentStatus.Completed
                             && a.AssignmentStatus != AssignmentStatus.FalseReport)
                    .Select(a => new TeamAssignmentLine
                    {
                        ReportId = a.ReportId,
                        ReferenceCode = a.Report!.ReferenceCode,
                        EmergencyType = a.Report.EmergencyType!.Name,
                        Status = a.AssignmentStatus
                    })
                    .ToList()
            })
            .ToListAsync();

        return View(new TeamsViewModel { Teams = teams });
    }

    // =====================================================================
    //  OVERVIEW  /Dispatcher/Overview
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Overview()
    {
        return View(await BuildOverviewAsync());
    }

    // Polled by the Overview page every 10 seconds
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> OverviewData()
    {
        return Json(await BuildOverviewAsync());
    }

    private async Task<OverviewViewModel> BuildOverviewAsync()
    {
        var ph = TimeSpan.FromHours(8);
        var startOfToday = DateTime.SpecifyKind((DateTime.UtcNow + ph).Date - ph, DateTimeKind.Utc);

        var reports = _db.EmergencyReports.AsNoTracking();

        var active = await reports.CountAsync(r =>
            r.Status != ReportStatus.Resolved && r.Status != ReportStatus.FalseReport);
        var awaiting = await reports.CountAsync(r => r.Status == ReportStatus.Submitted);
        var receivedToday = await reports.CountAsync(r => r.CreatedAt >= startOfToday);

        var resolvedToday = await reports
            .Where(r => r.Status == ReportStatus.Resolved && (r.UpdatedAt ?? r.CreatedAt) >= startOfToday)
            .Select(r => new { r.CreatedAt, r.UpdatedAt })
            .ToListAsync();

        int? avgMinutes = resolvedToday.Count > 0
            ? (int)Math.Round(resolvedToday.Average(r => ((r.UpdatedAt ?? r.CreatedAt) - r.CreatedAt).TotalMinutes))
            : null;

        var teams = _db.RescueTeams.AsNoTracking();
        var teamsTotal = await teams.CountAsync();
        var teamsBusy = await teams.CountAsync(t => t.AvailabilityStatus == TeamAvailability.Busy);
        var teamsAvailable = await teams.CountAsync(t => t.AvailabilityStatus == TeamAvailability.Available);

        return new OverviewViewModel
        {
            ActiveIncidents = active,
            ReceivedToday = receivedToday,
            AwaitingVerification = awaiting,
            TeamsDeployed = teamsBusy,
            TeamsAvailable = teamsAvailable,
            TeamsTotal = teamsTotal,
            ResolvedToday = resolvedToday.Count,
            AvgResolutionMinutes = avgMinutes
        };
    }

    // =====================================================================
    //  EDIT REPORT DETAILS 
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> EditReport(int id, string? q)
    {
        var r = await _db.EmergencyReports.AsNoTracking().FirstOrDefaultAsync(x => x.ReportId == id);
        if (r is null) return NotFound();

        if (IsClosed(r.Status))
        {
            TempData["FlashError"] = $"{r.ReferenceCode} is closed and can no longer be edited.";
            return RedirectToAction(nameof(Incidents), new { id, q });
        }

        var model = new EditReportViewModel
        {
            ReportId = r.ReportId,
            ReferenceCode = r.ReferenceCode,
            EmergencyTypeId = r.EmergencyTypeId,
            IncidentLoc = r.IncidentLoc,
            IncidentDescription = r.IncidentDescription,
            ReporterName = r.ReporterName,
            ContactNumber = r.ContactNumber ?? string.Empty,
            Query = q
        };
        await LoadTypesAsync(model, r.EmergencyTypeId);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditReport(EditReportViewModel model)
    {
        var report = await _db.EmergencyReports
            .Include(r => r.EmergencyType)
            .FirstOrDefaultAsync(r => r.ReportId == model.ReportId);
        if (report is null) return NotFound();

        if (IsClosed(report.Status))
        {
            TempData["FlashError"] = $"{report.ReferenceCode} is closed and can no longer be edited.";
            return RedirectToAction(nameof(Incidents), new { id = model.ReportId, q = model.Query });
        }

        model.ReferenceCode = report.ReferenceCode;

        EmergencyType? newType = null;
        if (model.EmergencyTypeId is int typeId)
        {
            newType = await _db.EmergencyTypes.FirstOrDefaultAsync(t =>
                t.EmergencyTypeId == typeId && (t.IsActive || t.EmergencyTypeId == report.EmergencyTypeId));
            if (newType is null)
                ModelState.AddModelError(nameof(model.EmergencyTypeId), "Please select a valid type of emergency.");
        }

        if (!ModelState.IsValid)
        {
            await LoadTypesAsync(model, report.EmergencyTypeId);
            return View(model);
        }

        var loc = model.IncidentLoc.Trim();
        var description = model.IncidentDescription.Trim();
        var contact = model.ContactNumber.Trim();
        var name = string.IsNullOrWhiteSpace(model.ReporterName) ? null : model.ReporterName.Trim();

        var changes = new List<string>();

        if (report.EmergencyTypeId != newType!.EmergencyTypeId)
        {
            changes.Add($"Type: '{report.EmergencyType?.Name}' -> '{newType.Name}'");
            report.EmergencyType = newType;
        }
        if (report.IncidentLoc != loc)
        {
            changes.Add($"Location: '{Shorten(report.IncidentLoc)}' -> '{Shorten(loc)}'");
            report.IncidentLoc = loc;
        }
        if (report.IncidentDescription != description)
        {
            changes.Add("Report details edited");
            report.IncidentDescription = description;
        }
        if (report.ReporterName != name)
        {
            changes.Add($"Reporter name: '{Shorten(report.ReporterName)}' -> '{Shorten(name)}'");
            report.ReporterName = name;
        }
        if (report.ContactNumber != contact)
        {
            changes.Add("Contact number changed"); 
            report.ContactNumber = contact;
        }

        if (changes.Count == 0)
        {
            TempData["Flash"] = "No changes were made.";
            return RedirectToAction(nameof(Incidents), new { id = model.ReportId, q = model.Query });
        }

        report.UpdatedAt = DateTime.UtcNow;

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId(),
            Action = "ReportEdited",
            EntityName = nameof(EmergencyReport),
            EntityId = report.ReportId.ToString(),
            Details = $"{report.ReferenceCode}: {string.Join("; ", changes)}"
        });

        try
        {
            await _db.SaveChangesAsync();
            TempData["Flash"] = $"{report.ReferenceCode} updated.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to edit report {ReportId}", model.ReportId);
            ModelState.AddModelError(string.Empty, "Could not save the changes. Please try again.");
            await LoadTypesAsync(model, report.EmergencyTypeId);
            return View(model);
        }

        return RedirectToAction(nameof(Incidents), new { id = model.ReportId, q = model.Query });
    }

    private static bool IsClosed(ReportStatus s) => s is ReportStatus.Resolved or ReportStatus.FalseReport;

    private static string Shorten(string? value) =>
        string.IsNullOrEmpty(value) ? "(empty)" : value.Length <= 60 ? value : value[..60] + "...";

    private async Task LoadTypesAsync(ReportFormViewModel model, int currentTypeId)
    {
        model.EmergencyTypes = await _db.EmergencyTypes.AsNoTracking()
            .Where(t => t.IsActive || t.EmergencyTypeId == currentTypeId)
            .OrderBy(t => t.EmergencyTypeId)
            .Select(t => new SelectListItem { Value = t.EmergencyTypeId.ToString(), Text = t.Name })
            .ToListAsync();
    }

    // ---------- helpers ----------
    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null;
}