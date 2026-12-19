using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;
// Only a user profile with the "Dispatcher" role can access.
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
                UpdatedAt = r.UpdatedAt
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
            col.Cards = (col.OldestFirst
                    ? inColumn.OrderBy(c => c.CreatedAt)
                    : inColumn.OrderByDescending(c => c.UpdatedAt ?? c.CreatedAt))
                .ToList();
        }

        IncidentDetailsViewModel? selected = null;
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
        }

        return View(new IncidentsBoardViewModel
        {
            Columns = columns,
            Selected = selected,
            SelectedId = id,
            Query = q
        });
    }

    // Verify a Report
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

        // Record Dispatcher to the Ticket Audit Log
        Guid? userId = Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null;
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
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
}