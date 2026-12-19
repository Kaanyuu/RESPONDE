using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Responde.Data;

namespace Responde.ViewComponents;

public record StaffChipViewModel(string Name, string Role, string Initials);

// Shows the signed-in staff member's name and role.
// This is used in the top-right corner of the Dispatcher interface.
public class StaffChipViewComponent : ViewComponent
{
    private readonly AppDbContext _db;

    public StaffChipViewComponent(AppDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var name = UserClaimsPrincipal.Identity?.Name ?? "Staff";
        var role = string.Empty;

        var idValue = UserClaimsPrincipal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (Guid.TryParse(idValue, out var userId))
        {
            var profile = await _db.UserProfiles.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => new { p.FullName, p.Role })
                .FirstOrDefaultAsync();

            if (profile is not null)
            {
                name = profile.FullName;
                role = profile.Role.ToString();
            }
        }

        return View(new StaffChipViewModel(name, role, GetInitials(name)));
    }

    private static string GetInitials(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return "?";
        if (parts.Length == 1) return parts[0][..1].ToUpperInvariant();
        return (parts[0][..1] + parts[^1][..1]).ToUpperInvariant();
    }
}