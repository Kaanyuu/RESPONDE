using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

public class HomeController : Controller
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O/1/I
    private readonly AppDbContext _db;
    private readonly ILogger<HomeController> _logger;

    public HomeController(AppDbContext db, ILogger<HomeController> logger)
    {
        _db = db;
        _logger = logger;
    }

    // Landing page and report form
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = new ReportFormViewModel();
        await LoadEmergencyTypesAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ReportFormViewModel model)
    {
        // The dropdown value must be a real, active type on the server on table EmergencyTypes. The client could have been tampered with.
        if (model.EmergencyTypeId is int typeId &&
            !await _db.EmergencyTypes.AnyAsync(t => t.EmergencyTypeId == typeId && t.IsActive))
        {
            ModelState.AddModelError(nameof(model.EmergencyTypeId), "Please select a valid type of emergency.");
        }

        if (!ModelState.IsValid)
        {
            await LoadEmergencyTypesAsync(model);
            return View(model);
        }

        // Duplicate Submit guard 
        string? existingCode = null;
        try
        {
            var typeValue = model.EmergencyTypeId!.Value;
            var location = model.IncidentLoc.Trim();
            var description = model.IncidentDescription.Trim();
            var contact = model.ContactNumber.Trim();
            var since = DateTime.UtcNow.AddMinutes(-2);

            existingCode = await _db.EmergencyReports.AsNoTracking()
                .Where(r => r.CreatedAt >= since
                         && r.EmergencyTypeId == typeValue
                         && r.ContactNumber == contact
                         && r.IncidentLoc == location
                         && r.IncidentDescription == description)
                .Select(r => r.ReferenceCode)
                .FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Duplicate check failed; continuing with a normal save");
        }

        if (existingCode is not null)
            return RedirectToAction(nameof(Confirmation), new { code = existingCode });

        var report = new EmergencyReport
        {
            EmergencyTypeId = model.EmergencyTypeId!.Value,
            ReporterName = string.IsNullOrWhiteSpace(model.ReporterName) ? null : model.ReporterName.Trim(),
            ContactNumber = model.ContactNumber.Trim(),
            IncidentLoc = model.IncidentLoc.Trim(),
            IncidentDescription = model.IncidentDescription.Trim(),
            Status = ReportStatus.Submitted
        };

        try
        {
            await SaveWithUniqueCodeAsync(report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save emergency report");
            ModelState.AddModelError(string.Empty, "Failed to submit report. Please try again.");
            await LoadEmergencyTypesAsync(model);
            return View(model); // the typed data is kept, nothing is lost
        }

        // Post/Redirect/Get so a refresh doesn't resubmit the report
        return RedirectToAction(nameof(Confirmation), new { code = report.ReferenceCode });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(string? code)
    {
        if (string.IsNullOrWhiteSpace(code) ||
            !await _db.EmergencyReports.AnyAsync(r => r.ReferenceCode == code))
        {
            return RedirectToAction(nameof(Index));
        }

        return View("Confirmation", code);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    // ---------- helpers ----------

    private async Task LoadEmergencyTypesAsync(ReportFormViewModel model)
    {
        model.EmergencyTypes = await _db.EmergencyTypes
            .Where(t => t.IsActive)
            .OrderBy(t => t.EmergencyTypeId)
            .Select(t => new SelectListItem { Value = t.EmergencyTypeId.ToString(), Text = t.Name })
            .ToListAsync();
    }

    // The reference code only reaches the user after the save succeeds.
    // On edge cases of an unlikely duplicate, generate a new code and retry.
    private async Task SaveWithUniqueCodeAsync(EmergencyReport report)
    {
        _db.EmergencyReports.Add(report);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            report.ReferenceCode = GenerateReferenceCode();
            try
            {
                await _db.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                               { SqlState: PostgresErrorCodes.UniqueViolation }){}
        }

        throw new InvalidOperationException("Could not generate a unique reference code.");
    }

    private static string GenerateReferenceCode()
    {
        var chars = new char[6];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = CodeAlphabet[RandomNumberGenerator.GetInt32(CodeAlphabet.Length)];
        return "RSP-" + new string(chars);
    }
}