using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

public class ReportController : Controller
{
    private readonly AppDbContext _db;
    private readonly ILogger<ReportController> _logger;

    public ReportController(AppDbContext db, ILogger<ReportController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // Public report tracking: /Report/Track?code=RSP-XXXXXX
    [HttpGet]
    public async Task<IActionResult> Track(string? code)
    {
        var model = new TrackReportViewModel { Code = code?.Trim() };

        // Page opened without a code: just show the empty form
        if (code is null) return View(model);

        if (string.IsNullOrWhiteSpace(code))
        {
            model.Error = "Please enter your reference code.";
            return View(model);
        }

        var normalized = NormalizeCode(code);

        try
        {
            // Project only what the public may see
            model.Result = await _db.EmergencyReports
                .AsNoTracking()
                .Where(r => r.ReferenceCode == normalized)
                .Select(r => new TrackedReport
                {
                    ReferenceCode = r.ReferenceCode,
                    EmergencyType = r.EmergencyType!.Name,
                    Status = r.Status,
                    CreatedAt = r.CreatedAt,
                    UpdatedAt = r.UpdatedAt
                })
                .FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Report tracking lookup failed");
            model.Error = "Something went wrong. Please try again later.";
            return View(model);
        }

        if (model.Result is null)
            model.Error = "No matching report was found. Please check your reference code and try again.";

        return View(model);
    }

    // Convert-"k7m2qx", "RSP K7M2QX", "rsp-k7m2qx" to format: "RSP-K7M2QX"
    private static string NormalizeCode(string input)
    {
        var c = input.Trim().ToUpperInvariant().Replace(" ", "");
        if (c.StartsWith("RSP-")) return c;
        return c.StartsWith("RSP") ? "RSP-" + c[3..] : "RSP-" + c;
    }
}