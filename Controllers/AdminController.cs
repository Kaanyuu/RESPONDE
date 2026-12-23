using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private const int PageSize = 25;
    private readonly AppDbContext _db;
    private readonly UserManager<IdentityUser<Guid>> _userManager;
    private readonly ILogger<AdminController> _logger;

    public AdminController(AppDbContext db, UserManager<IdentityUser<Guid>> userManager, ILogger<AdminController> logger)
    {
        _db = db;
        _userManager = userManager;
        _logger = logger;
    }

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

    // =====================================================================
    //  USERS  /Admin/Users
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Users(string? q)
    {
        q = q?.Trim();
        if (q is { Length: > 100 }) q = q[..100];

        var joined = _db.UserProfiles.AsNoTracking()
            .Join(_db.Users.AsNoTracking(), p => p.UserId, u => u.Id, (p, u) => new { p, u });

        if (!string.IsNullOrEmpty(q))
        {
            var pattern = "%" + q.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            joined = joined.Where(x => EF.Functions.ILike(x.p.FullName, pattern) || EF.Functions.ILike(x.u.Email!, pattern));
        }

        var users = await joined
            .OrderBy(x => x.p.FullName)
            .Select(x => new UserRowViewModel
            {
                UserId = x.p.UserId,
                FullName = x.p.FullName,
                Email = x.u.Email ?? string.Empty,
                Role = x.p.Role,
                TeamName = x.p.Team != null ? x.p.Team.TeamName : null,
                LockoutEnd = x.u.LockoutEnd
            })
            .ToListAsync();

        return View(new UsersListViewModel { Users = users, Q = q, CurrentUserId = CurrentUserId() ?? Guid.Empty });
    }

    // ---------- create ----------
    [HttpGet]
    public async Task<IActionResult> CreateUser()
    {
        var model = new CreateUserViewModel();
        await LoadTeamsAsync(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserViewModel model)
    {
        var email = model.Email.Trim();

        ValidateRoleAndTeam(model);

        if (ModelState.IsValid && await _userManager.FindByEmailAsync(email) is not null)
            ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");

        if (!ModelState.IsValid)
        {
            await LoadTeamsAsync(model);
            return View(model);
        }

        var role = model.Role!.Value;
        var teamId = role == UserRole.Responder ? model.TeamId : null;

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            var user = new IdentityUser<Guid> { Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true };

            var created = await _userManager.CreateAsync(user, model.Password);
            if (!created.Succeeded)
            {
                await tx.RollbackAsync();
                AddIdentityErrors(created);
                await LoadTeamsAsync(model);
                return View(model);
            }

            var added = await _userManager.AddToRoleAsync(user, role.ToString());
            if (!added.Succeeded)
            {
                await tx.RollbackAsync();
                AddIdentityErrors(added);
                await LoadTeamsAsync(model);
                return View(model);
            }

            _db.UserProfiles.Add(new UserProfile
            {
                UserId = user.Id,
                FullName = model.FullName.Trim(),
                Role = role,
                TeamId = teamId
            });

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserId(),
                Action = "UserCreated",
                EntityName = "User",
                EntityId = user.Id.ToString(),
                Details = $"Created {role} account for {model.FullName.Trim()} ({email})"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Flash"] = $"Account created for {model.FullName.Trim()}. Give them the password privately.";
            return RedirectToAction(nameof(Users));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create user {Email}", email);
            ModelState.AddModelError(string.Empty, "Could not create the account. Please try again.");
            await LoadTeamsAsync(model);
            return View(model);
        }
    }

    // ---------- edit name, role and team----------
    [HttpGet]
    public async Task<IActionResult> EditUser(Guid id)
    {
        var model = await BuildEditModelAsync(id);
        if (model is null) return NotFound();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditUser(EditUserViewModel model)
    {
        var profile = await _db.UserProfiles.FirstOrDefaultAsync(p => p.UserId == model.UserId);
        var user = await _userManager.FindByIdAsync(model.UserId.ToString());
        if (profile is null || user is null) return NotFound();

        var isSelf = model.UserId == CurrentUserId();
        model.Email = user.Email;
        model.IsSelf = isSelf;
        model.IsDeactivated = AccountState.IsDeactivated(user.LockoutEnd);

        ValidateRoleAndTeam(model);

        var newRole = model.Role ?? profile.Role;

        if (isSelf && newRole != profile.Role)
            ModelState.AddModelError(nameof(model.Role), "You can't change your own role.");

        if (ModelState.IsValid && profile.Role == UserRole.Admin && newRole != UserRole.Admin
            && !await HasOtherActiveAdminAsync(profile.UserId))
            ModelState.AddModelError(nameof(model.Role), "This is the only active administrator, so the role can't be changed.");

        if (!ModelState.IsValid)
        {
            await LoadTeamsAsync(model);
            return View(model);
        }

        var newTeamId = newRole == UserRole.Responder ? model.TeamId : null;
        var newName = model.FullName.Trim();

        var changes = new List<string>();
        if (profile.FullName != newName) changes.Add($"Name: '{profile.FullName}' -> '{newName}'");
        if (profile.Role != newRole) changes.Add($"Role: {profile.Role} -> {newRole}");
        if (profile.TeamId != newTeamId) changes.Add("Team changed");

        if (changes.Count == 0)
        {
            TempData["Flash"] = "No changes were made.";
            return RedirectToAction(nameof(EditUser), new { id = model.UserId });
        }

        await using var tx = await _db.Database.BeginTransactionAsync();
        try
        {
            if (profile.Role != newRole)
            {
                var currentRoles = await _userManager.GetRolesAsync(user);
                var removed = await _userManager.RemoveFromRolesAsync(user, currentRoles);
                var added = removed.Succeeded ? await _userManager.AddToRoleAsync(user, newRole.ToString()) : removed;
                if (!added.Succeeded)
                {
                    await tx.RollbackAsync();
                    AddIdentityErrors(added);
                    await LoadTeamsAsync(model);
                    return View(model);
                }
                await _userManager.UpdateSecurityStampAsync(user); 
            }

            profile.FullName = newName;
            profile.Role = newRole;
            profile.TeamId = newTeamId;

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserId(),
                Action = "UserUpdated",
                EntityName = "User",
                EntityId = profile.UserId.ToString(),
                Details = $"{user.Email}: {string.Join("; ", changes)}"
            });

            await _db.SaveChangesAsync();
            await tx.CommitAsync();

            TempData["Flash"] = "Changes saved.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update user {UserId}", model.UserId);
            ModelState.AddModelError(string.Empty, "Could not save the changes. Please try again.");
            await LoadTeamsAsync(model);
            return View(model);
        }

        return RedirectToAction(nameof(EditUser), new { id = model.UserId });
    }

    // ---------- reset password ----------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(Guid id, string? newPassword, string? confirmPassword)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();

        if (string.IsNullOrEmpty(newPassword))
        {
            TempData["FlashError"] = "Please enter a new password.";
            return RedirectToAction(nameof(EditUser), new { id });
        }
        if (newPassword != confirmPassword)
        {
            TempData["FlashError"] = "The two passwords don't match.";
            return RedirectToAction(nameof(EditUser), new { id });
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var result = await _userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            TempData["FlashError"] = string.Join(" ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(EditUser), new { id });
        }

        await _userManager.ResetAccessFailedCountAsync(user);

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId(),
            Action = "PasswordReset",
            EntityName = "User",
            EntityId = id.ToString(),
            Details = $"Password reset for {user.Email}"
        });
        await _db.SaveChangesAsync();

        TempData["Flash"] = $"Password reset for {user.Email}. Give the new password to them privately.";
        return RedirectToAction(nameof(EditUser), new { id });
    }

    // ---------- deactivate / reactivate ----------
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(Guid id, bool active)
    {
        var user = await _userManager.FindByIdAsync(id.ToString());
        var profile = await _db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == id);
        if (user is null || profile is null) return NotFound();

        if (!active)
        {
            if (id == CurrentUserId())
            {
                TempData["FlashError"] = "You can't deactivate your own account.";
                return RedirectToAction(nameof(EditUser), new { id });
            }

            if (profile.Role == UserRole.Admin && !await HasOtherActiveAdminAsync(id))
            {
                TempData["FlashError"] = "This is the only active administrator, so it can't be deactivated.";
                return RedirectToAction(nameof(EditUser), new { id });
            }

            await _userManager.SetLockoutEnabledAsync(user, true);
            await _userManager.SetLockoutEndDateAsync(user, AccountState.DeactivatedUntil);
            await _userManager.UpdateSecurityStampAsync(user);
        }
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId(),
            Action = active ? "UserReactivated" : "UserDeactivated",
            EntityName = "User",
            EntityId = id.ToString(),
            Details = $"{(active ? "Reactivated" : "Deactivated")} {user.Email}"
        });
        await _db.SaveChangesAsync();

        TempData["Flash"] = active ? $"{user.Email} reactivated." : $"{user.Email} deactivated. They can no longer sign in.";
        return RedirectToAction(nameof(EditUser), new { id });
    }

    // ---------- user helpers ----------
    private Guid? CurrentUserId() =>
        Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null;

    private async Task<EditUserViewModel?> BuildEditModelAsync(Guid id)
    {
        var profile = await _db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == id);
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (profile is null || user is null) return null;

        var model = new EditUserViewModel
        {
            UserId = id,
            FullName = profile.FullName,
            Role = profile.Role,
            TeamId = profile.TeamId,
            Email = user.Email,
            IsSelf = id == CurrentUserId(),
            IsDeactivated = AccountState.IsDeactivated(user.LockoutEnd)
        };
        await LoadTeamsAsync(model);
        return model;
    }

    private void ValidateRoleAndTeam(StaffFormBase model)
    {
        if (model.Role == UserRole.Responder && model.TeamId is null)
            ModelState.AddModelError(nameof(model.TeamId), "Please choose a rescue team for a responder.");
    }

    private async Task LoadTeamsAsync(StaffFormBase model)
    {
        model.Teams = await _db.RescueTeams.AsNoTracking()
            .OrderBy(t => t.TeamName)
            .Select(t => new SelectListItem { Value = t.TeamId.ToString(), Text = t.TeamName })
            .ToListAsync();
    }

    private async Task<bool> HasOtherActiveAdminAsync(Guid exceptUserId)
    {
        var threshold = AccountState.Threshold;
        return await _db.UserProfiles.AsNoTracking()
            .Join(_db.Users.AsNoTracking(), p => p.UserId, u => u.Id, (p, u) => new { p, u })
            .AnyAsync(x => x.p.Role == UserRole.Admin
                        && x.p.UserId != exceptUserId
                        && (x.u.LockoutEnd == null || x.u.LockoutEnd < threshold));
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        foreach (var message in result.Errors.Select(e => e.Description).Distinct())
            ModelState.AddModelError(string.Empty, message);
    }

    // =====================================================================
    //  RESCUE TEAMS MANAGEMENT  /Admin/Teams
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> Teams()
    {
        var teams = await _db.RescueTeams.AsNoTracking()
            .OrderBy(t => t.TeamName)
            .Select(t => new TeamRowViewModel
            {
                TeamId = t.TeamId,
                TeamName = t.TeamName,
                TeamDescription = t.TeamDescription,
                Availability = t.AvailabilityStatus,
                MemberCount = t.Members.Count,
                OpenAssignments = t.Assignments.Count(a => a.AssignmentStatus != AssignmentStatus.Completed
                                                        && a.AssignmentStatus != AssignmentStatus.FalseReport)
            })
            .ToListAsync();

        return View(new AdminTeamsViewModel { Teams = teams });
    }

    [HttpGet]
    public IActionResult CreateTeam() =>
        View("TeamForm", new TeamFormViewModel { Availability = TeamAvailability.Available });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTeam(TeamFormViewModel model)
    {
        var name = model.TeamName.Trim();

        if (await _db.RescueTeams.AnyAsync(t => t.TeamName.ToLower() == name.ToLower()))
            ModelState.AddModelError(nameof(model.TeamName), "A team with this name already exists.");

        if (!ModelState.IsValid) return View("TeamForm", model);

        var availability = model.Availability == TeamAvailability.Offline ? TeamAvailability.Offline : TeamAvailability.Available;
        var description = string.IsNullOrWhiteSpace(model.TeamDescription) ? null : model.TeamDescription.Trim();

        try
        {
           
            await SyncIdentitySequenceAsync("RescueTeams", "TeamId");

            _db.RescueTeams.Add(new RescueTeam
            {
                TeamName = name,
                TeamDescription = description,
                AvailabilityStatus = availability
            });

            _db.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserId(),
                Action = "TeamCreated",
                EntityName = nameof(RescueTeam),
                Details = $"Created team '{name}' ({availability})"
            });

            await _db.SaveChangesAsync();
            TempData["Flash"] = $"Team '{name}' created. Add responders to it from the Users page.";
            return RedirectToAction(nameof(Teams));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create team {Name}", name);
            ModelState.AddModelError(string.Empty, "Could not create the team. Please try again.");
            return View("TeamForm", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> EditTeam(int id)
    {
        var team = await _db.RescueTeams.AsNoTracking().FirstOrDefaultAsync(t => t.TeamId == id);
        if (team is null) return NotFound();

        var model = new TeamFormViewModel
        {
            TeamId = team.TeamId,
            TeamName = team.TeamName,
            TeamDescription = team.TeamDescription,
            Availability = team.AvailabilityStatus
        };
        await FillTeamExtrasAsync(model, team.TeamId);
        return View("TeamForm", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditTeam(TeamFormViewModel model)
    {
        var team = await _db.RescueTeams.FirstOrDefaultAsync(t => t.TeamId == model.TeamId);
        if (team is null) return NotFound();

        await FillTeamExtrasAsync(model, team.TeamId);

        var name = model.TeamName.Trim();
        var description = string.IsNullOrWhiteSpace(model.TeamDescription) ? null : model.TeamDescription.Trim();

        if (await _db.RescueTeams.AnyAsync(t => t.TeamId != team.TeamId && t.TeamName.ToLower() == name.ToLower()))
            ModelState.AddModelError(nameof(model.TeamName), "A team with this name already exists.");

        if (!model.AvailabilityLocked
            && model.Availability is not (TeamAvailability.Available or TeamAvailability.Offline))
            ModelState.AddModelError(nameof(model.Availability), "Choose Available or Offline.");

        if (!ModelState.IsValid) return View("TeamForm", model);

        var changes = new List<string>();
        if (team.TeamName != name) { changes.Add($"Name: '{team.TeamName}' -> '{name}'"); team.TeamName = name; }
        if (team.TeamDescription != description) { changes.Add("Description changed"); team.TeamDescription = description; }

        if (!model.AvailabilityLocked && team.AvailabilityStatus != model.Availability!.Value)
        {
            changes.Add($"Availability: {team.AvailabilityStatus} -> {model.Availability.Value}");
            team.AvailabilityStatus = model.Availability.Value;
        }

        if (changes.Count == 0)
        {
            TempData["Flash"] = "No changes were made.";
            return RedirectToAction(nameof(EditTeam), new { id = team.TeamId });
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId(),
            Action = "TeamUpdated",
            EntityName = nameof(RescueTeam),
            EntityId = team.TeamId.ToString(),
            Details = $"{team.TeamName}: {string.Join("; ", changes)}"
        });

        try
        {
            await _db.SaveChangesAsync();
            TempData["Flash"] = "Team saved.";
            return RedirectToAction(nameof(EditTeam), new { id = team.TeamId });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update team {TeamId}", team.TeamId);
            ModelState.AddModelError(string.Empty, "Could not save the changes. Please try again.");
            return View("TeamForm", model);
        }
    }

    private async Task FillTeamExtrasAsync(TeamFormViewModel model, int teamId)
    {
        model.Members = await _db.UserProfiles.AsNoTracking()
            .Where(p => p.TeamId == teamId)
            .OrderBy(p => p.FullName)
            .Select(p => new MemberLine(p.UserId, p.FullName))
            .ToListAsync();

        model.OpenAssignments = await _db.RescueAssignments.AsNoTracking()
            .CountAsync(a => a.TeamId == teamId
                          && a.AssignmentStatus != AssignmentStatus.Completed
                          && a.AssignmentStatus != AssignmentStatus.FalseReport);
    }

    // =====================================================================
    //  EMERGENCY TYPES MANAGEMENT  /Admin/EmergencyTypes
    // =====================================================================
    [HttpGet]
    public async Task<IActionResult> EmergencyTypes()
    {
        var types = await _db.EmergencyTypes.AsNoTracking()
            .OrderByDescending(t => t.IsActive).ThenBy(t => t.Name)
            .Select(t => new EmergencyTypeRowViewModel
            {
                EmergencyTypeId = t.EmergencyTypeId,
                Name = t.Name,
                IsActive = t.IsActive,
                ReportCount = t.Reports.Count
            })
            .ToListAsync();

        return View(new AdminTypesViewModel { Types = types });
    }

    [HttpGet]
    public IActionResult CreateType() => View("TypeForm", new EmergencyTypeFormViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateType(EmergencyTypeFormViewModel model)
    {
        var name = model.Name.Trim();

        if (await _db.EmergencyTypes.AnyAsync(t => t.Name.ToLower() == name.ToLower()))
            ModelState.AddModelError(nameof(model.Name), "An emergency type with this name already exists.");

        if (!ModelState.IsValid) return View("TypeForm", model);

        try
        {
            await SyncIdentitySequenceAsync("EmergencyTypes", "EmergencyTypeId");

            _db.EmergencyTypes.Add(new EmergencyType { Name = name, IsActive = true });
            _db.AuditLogs.Add(new AuditLog
            {
                UserId = CurrentUserId(),
                Action = "EmergencyTypeCreated",
                EntityName = nameof(EmergencyType),
                Details = $"Created emergency type '{name}'"
            });

            await _db.SaveChangesAsync();
            TempData["Flash"] = $"'{name}' added. It now appears in the public report form.";
            return RedirectToAction(nameof(EmergencyTypes));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create emergency type {Name}", name);
            ModelState.AddModelError(string.Empty, "Could not add the emergency type. Please try again.");
            return View("TypeForm", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> EditType(int id)
    {
        var type = await _db.EmergencyTypes.AsNoTracking().FirstOrDefaultAsync(t => t.EmergencyTypeId == id);
        if (type is null) return NotFound();

        return View("TypeForm", new EmergencyTypeFormViewModel
        {
            EmergencyTypeId = type.EmergencyTypeId,
            Name = type.Name,
            IsActive = type.IsActive
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditType(EmergencyTypeFormViewModel model)
    {
        var type = await _db.EmergencyTypes.FirstOrDefaultAsync(t => t.EmergencyTypeId == model.EmergencyTypeId);
        if (type is null) return NotFound();

        var name = model.Name.Trim();

        if (await _db.EmergencyTypes.AnyAsync(t => t.EmergencyTypeId != type.EmergencyTypeId && t.Name.ToLower() == name.ToLower()))
            ModelState.AddModelError(nameof(model.Name), "An emergency type with this name already exists.");

        if (!model.IsActive && type.IsActive
            && !await _db.EmergencyTypes.AnyAsync(t => t.IsActive && t.EmergencyTypeId != type.EmergencyTypeId))
            ModelState.AddModelError(nameof(model.IsActive),
                "At least one emergency type must stay active, otherwise nobody can submit a report.");

        if (!ModelState.IsValid) return View("TypeForm", model);

        var changes = new List<string>();
        if (type.Name != name) { changes.Add($"Name: '{type.Name}' -> '{name}'"); type.Name = name; }
        if (type.IsActive != model.IsActive)
        {
            changes.Add(model.IsActive ? "Reactivated" : "Deactivated");
            type.IsActive = model.IsActive;
        }

        if (changes.Count == 0)
        {
            TempData["Flash"] = "No changes were made.";
            return RedirectToAction(nameof(EmergencyTypes));
        }

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId(),
            Action = "EmergencyTypeUpdated",
            EntityName = nameof(EmergencyType),
            EntityId = type.EmergencyTypeId.ToString(),
            Details = $"{type.Name}: {string.Join("; ", changes)}"
        });

        try
        {
            await _db.SaveChangesAsync();
            TempData["Flash"] = "Emergency type saved.";
            return RedirectToAction(nameof(EmergencyTypes));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update emergency type {Id}", type.EmergencyTypeId);
            ModelState.AddModelError(string.Empty, "Could not save the changes. Please try again.");
            return View("TypeForm", model);
        }
    }

    
    private async Task SyncIdentitySequenceAsync(string table, string column)
    {
        var sql = $"SELECT setval(pg_get_serial_sequence('\"{table}\"', '{column}'), " +
                  $"(SELECT COALESCE(MAX(\"{column}\"), 1) FROM \"{table}\"))";
        await _db.Database.ExecuteSqlRawAsync(sql);
    }
}