using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Responde.Models;

public record UserOption(Guid Id, string Name);

public class AuditRowViewModel
{
    public DateTime At { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string? UserRole { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Entity { get; set; } = string.Empty;
    public string? Details { get; set; }
}

public class AuditLogsViewModel
{
    public List<AuditRowViewModel> Rows { get; set; } = new();

    public string? Type { get; set; }
    public Guid? UserId { get; set; }
    public string? Q { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }

    public List<string> Actions { get; set; } = new();
    public List<UserOption> Users { get; set; } = new();

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public int TotalCount { get; set; }
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));

    public bool HasFilters => !string.IsNullOrEmpty(Type) || UserId.HasValue || !string.IsNullOrWhiteSpace(Q)
                              || From.HasValue || To.HasValue;
}

public static class AuditFormat
{
    public static string ActionLabel(string action) => action switch
    {
        "ReportVerified" => "Report verified",
        "ReportEdited" => "Report edited",
        "TeamsAssigned" => "Teams assigned",
        "AssignmentStatusChanged" => "Assignment status changed",
        "ReportResolved" => "Report resolved",
        "UserCreated" => "User created",
        "UserUpdated" => "User updated",
        "UserDeactivated" => "User deactivated",
        "UserReactivated" => "User reactivated",
        "PasswordReset" => "Password reset",
        "TeamCreated" => "Team created",
        "TeamUpdated" => "Team updated",
        "EmergencyTypeCreated" => "Emergency type created",
        "EmergencyTypeUpdated" => "Emergency type updated",
        "SignedIn" => "Signed in",
        "SignedOut" => "Signed out",
        "SignInFailed" => "Sign-in failed",

        _ => System.Text.RegularExpressions.Regex.Replace(action, "(?<=[a-z])(?=[A-Z])", " ")
    };

    public static string ActionBadge(string action) => action switch
    {
        "SignInFailed" or "UserDeactivated" => "badge-critical",
        "UserCreated" or "UserUpdated" or "UserReactivated" or "PasswordReset"
            or "TeamCreated" or "TeamUpdated" or "EmergencyTypeCreated" or "EmergencyTypeUpdated" => "badge-warning",
        "ReportResolved" => "badge-active",
        "ReportEdited" => "badge-warning",
        "SignedIn" or "SignedOut" => "badge-neutral",
        _ => "badge-info"
    };
}


// ---------------------------------------------------------------------
//  Users
// ---------------------------------------------------------------------

public static class AccountState
{
    public static readonly DateTimeOffset DeactivatedUntil = new(2100, 1, 1, 0, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Threshold = new(2099, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static bool IsDeactivated(DateTimeOffset? lockoutEnd) => lockoutEnd is { } e && e >= Threshold;
}

public static class UserFormat
{
    public static string RoleBadge(UserRole role) => role switch
    {
        UserRole.Admin => "badge-warning",
        UserRole.Dispatcher => "badge-info",
        _ => "badge-active"
    };
}

public class UserRowViewModel
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public string? TeamName { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public bool IsDeactivated => AccountState.IsDeactivated(LockoutEnd);
}

public class UsersListViewModel
{
    public List<UserRowViewModel> Users { get; set; } = new();
    public string? Q { get; set; }
    public Guid CurrentUserId { get; set; }
}

// Fields shared by "create" and "edit"
public class StaffFormBase
{
    [Required(ErrorMessage = "Please enter the full name.")]
    [StringLength(100, ErrorMessage = "Name must be 100 characters or fewer.")]
    [Display(Name = "Full name")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please choose a role.")]
    public UserRole? Role { get; set; }

    public int? TeamId { get; set; }

    [ValidateNever]
    public List<SelectListItem> Teams { get; set; } = new();

    [ValidateNever]
    public List<SelectListItem> Roles { get; } = Enum.GetValues<UserRole>()
        .Select(r => new SelectListItem(r.ToString(), r.ToString())).ToList();
}

public class CreateUserViewModel : StaffFormBase
{
    [Required(ErrorMessage = "Please enter an email address.")]
    [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please enter a password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm the password.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "The two passwords don't match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class EditUserViewModel : StaffFormBase
{
    public Guid UserId { get; set; }

    public string? Email { get; set; }
    public bool IsSelf { get; set; }
    public bool IsDeactivated { get; set; }
}


// ---------------------------------------------------------------------
//  Rescue teams (admin)
// ---------------------------------------------------------------------
public class TeamRowViewModel
{
    public int TeamId { get; set; }
    public string TeamName { get; set; } = string.Empty;
    public string? TeamDescription { get; set; }
    public TeamAvailability Availability { get; set; }
    public int MemberCount { get; set; }
    public int OpenAssignments { get; set; }
}

public class AdminTeamsViewModel
{
    public List<TeamRowViewModel> Teams { get; set; } = new();
}

public record MemberLine(Guid UserId, string FullName);

public class TeamFormViewModel
{
    public int? TeamId { get; set; }  

    [Required(ErrorMessage = "Please enter the team name.")]
    [StringLength(100, ErrorMessage = "Name must be 100 characters or fewer.")]
    [Display(Name = "Team name")]
    public string TeamName { get; set; } = string.Empty;

    [StringLength(255, ErrorMessage = "Description must be 255 characters or fewer.")]
    [Display(Name = "Description")]
    public string? TeamDescription { get; set; }

    public TeamAvailability? Availability { get; set; }

    [ValidateNever] public List<MemberLine> Members { get; set; } = new();
    [ValidateNever] public int OpenAssignments { get; set; }

    public bool AvailabilityLocked => OpenAssignments > 0;
}

// ---------------------------------------------------------------------
//  Emergency types (admin)
// ---------------------------------------------------------------------
public class EmergencyTypeRowViewModel
{
    public int EmergencyTypeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int ReportCount { get; set; }
}

public class AdminTypesViewModel
{
    public List<EmergencyTypeRowViewModel> Types { get; set; } = new();
}

public class EmergencyTypeFormViewModel
{
    public int? EmergencyTypeId { get; set; } 

    [Required(ErrorMessage = "Please enter the name.")]
    [StringLength(50, ErrorMessage = "Name must be 50 characters or fewer.")]
    [Display(Name = "Name")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;
}