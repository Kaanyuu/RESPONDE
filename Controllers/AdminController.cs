using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private const int PageSize = 25;
    private readonly AppDbContext _db;

    public AdminController(AppDbContext db) => _db = db;

    [HttpGet]
    public IActionResult Index() => RedirectToAction(nameof(AuditLogs));

    // =====================================================================
    //  AUDIT LOGS  /Admin/AuditLogs
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> AuditLogs(string? type, Guid? userId, string? q, DateTime? from, DateTime? to, int page = 1)
    {
        q = q?.Trim();
        if (q is { Length: > 100 }) q = q[..100];

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrEmpty(type))
            query = query.Where(a => a.Action == type);

        if (userId.HasValue)
            query = query.Where(a => a.UserId == userId);

        if (!string.IsNullOrEmpty(q))
        {
            var pattern = "%" + q.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            query = query.Where(a => EF.Functions.ILike(a.Details!, pattern) || EF.Functions.ILike(a.EntityId!, pattern));
        }

        var ph = TimeSpan.FromHours(8);
        if (from.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(from.Value.Date - ph, DateTimeKind.Utc);
            query = query.Where(a => a.CreatedAt >= fromUtc);
        }
        if (to.HasValue)
        {
            var toUtc = DateTime.SpecifyKind(to.Value.Date.AddDays(1) - ph, DateTimeKind.Utc);
            query = query.Where(a => a.CreatedAt < toUtc);
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var logs = await query
            .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.AuditLogId)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .ToListAsync();

        var ids = logs.Where(l => l.UserId.HasValue).Select(l => l.UserId!.Value).Distinct().ToList();
        var profiles = await _db.UserProfiles.AsNoTracking()
            .Where(p => ids.Contains(p.UserId))
            .Select(p => new { p.UserId, p.FullName, p.Role })
            .ToDictionaryAsync(p => p.UserId);

        var rows = logs.Select(l =>
        {
            profiles.TryGetValue(l.UserId ?? Guid.Empty, out var profile);
            return new AuditRowViewModel
            {
                At = l.CreatedAt,
                UserName = profile?.FullName ?? "Unknown / not signed in",
                UserRole = profile?.Role.ToString(),
                Action = l.Action,
                Entity = l.EntityName switch
                {
                    null => string.Empty,
                    "User" => "Account",
                    _ => l.EntityId is null ? l.EntityName : $"{l.EntityName} #{l.EntityId}"
                },
                Details = l.Details
            };
        }).ToList();

        var model = new AuditLogsViewModel
        {
            Rows = rows,
            Type = type,
            UserId = userId,
            Q = q,
            From = from,
            To = to,
            Page = page,
            PageSize = PageSize,
            TotalCount = total,
            Actions = await _db.AuditLogs.AsNoTracking().Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync(),
            Users = await _db.UserProfiles.AsNoTracking().OrderBy(p => p.FullName)
                .Select(p => new UserOption(p.UserId, p.FullName)).ToListAsync()
        };

        return View(model);
    }
}