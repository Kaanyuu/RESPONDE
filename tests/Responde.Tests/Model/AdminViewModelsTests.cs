using Responde.Models;
using Responde.Tests.TestHelpers;

namespace Responde.Tests.Models;

public class AccountStateTests
{
    [Fact]
    public void NoLockout_IsNotDeactivated()
    {
        Assert.False(AccountState.IsDeactivated(null));
    }

    [Fact]
    public void ShortLockoutAfterFailedAttempts_IsNotDeactivated()
    {
        Assert.False(AccountState.IsDeactivated(DateTimeOffset.UtcNow.AddMinutes(5)));
    }

    [Fact]
    public void LockoutUntil2100_IsDeactivated()
    {
        Assert.True(AccountState.IsDeactivated(AccountState.DeactivatedUntil));
    }

    [Fact]
    public void Threshold_IsTheFirstMomentCountedAsDeactivated()
    {
        Assert.True(AccountState.IsDeactivated(AccountState.Threshold));
        Assert.False(AccountState.IsDeactivated(AccountState.Threshold.AddSeconds(-1)));
    }

    [Fact]
    public void UserRow_ReportsDeactivatedFromItsLockoutEnd()
    {
        var row = new UserRowViewModel { LockoutEnd = AccountState.DeactivatedUntil };

        Assert.True(row.IsDeactivated);
    }
}

public class AuditFormatTests
{
    [Theory]
    [InlineData("ReportVerified", "Report verified")]
    [InlineData("TeamsAssigned", "Teams assigned")]
    [InlineData("AssignmentStatusChanged", "Assignment status changed")]
    [InlineData("ReportResolved", "Report resolved")]
    [InlineData("ReportEdited", "Report edited")]
    [InlineData("SignedIn", "Signed in")]
    [InlineData("SignedOut", "Signed out")]
    [InlineData("SignInFailed", "Sign-in failed")]
    [InlineData("UserDeactivated", "User deactivated")]
    [InlineData("PasswordReset", "Password reset")]
    public void KnownActions_HaveReadableLabels(string action, string label)
    {
        Assert.Equal(label, AuditFormat.ActionLabel(action));
    }

    [Fact]
    public void UnknownActions_AreSplitIntoWords()
    {
        Assert.Equal("Something Happened", AuditFormat.ActionLabel("SomethingHappened"));
    }

    [Theory]
    [InlineData("SignInFailed", "badge-critical")]
    [InlineData("UserDeactivated", "badge-critical")]
    [InlineData("ReportResolved", "badge-active")]
    [InlineData("ReportEdited", "badge-warning")]
    [InlineData("UserCreated", "badge-warning")]
    [InlineData("SignedIn", "badge-neutral")]
    [InlineData("TeamsAssigned", "badge-info")]
    public void Actions_GetTheirBadgeColour(string action, string badge)
    {
        Assert.Equal(badge, AuditFormat.ActionBadge(action));
    }
}

public class AuditLogsViewModelTests
{
    [Theory]
    [InlineData(0, 1)]     // an empty list still has one page
    [InlineData(1, 1)]
    [InlineData(25, 1)]
    [InlineData(26, 2)]
    [InlineData(100, 4)]
    [InlineData(101, 5)]
    public void TotalPages_RoundsUp(int totalCount, int expectedPages)
    {
        var model = new AuditLogsViewModel { TotalCount = totalCount, PageSize = 25 };

        Assert.Equal(expectedPages, model.TotalPages);
    }

    [Fact]
    public void HasFilters_IsFalse_ByDefault()
    {
        Assert.False(new AuditLogsViewModel().HasFilters);
    }

    [Fact]
    public void HasFilters_IgnoresAWhitespaceOnlySearch()
    {
        Assert.False(new AuditLogsViewModel { Q = "   " }.HasFilters);
    }

    [Fact]
    public void HasFilters_IsTrue_WhenAnyFilterIsSet()
    {
        Assert.True(new AuditLogsViewModel { Type = "ReportVerified" }.HasFilters);
        Assert.True(new AuditLogsViewModel { UserId = Guid.NewGuid() }.HasFilters);
        Assert.True(new AuditLogsViewModel { Q = "RSP-" }.HasFilters);
        Assert.True(new AuditLogsViewModel { From = new DateTime(2026, 12, 1) }.HasFilters);
        Assert.True(new AuditLogsViewModel { To = new DateTime(2026, 12, 31) }.HasFilters);
    }
}

public class UserFormatTests
{
    [Theory]
    [InlineData(UserRole.Admin, "badge-warning")]
    [InlineData(UserRole.Dispatcher, "badge-info")]
    [InlineData(UserRole.Responder, "badge-active")]
    public void RoleBadge_ByRole(UserRole role, string badge)
    {
        Assert.Equal(badge, UserFormat.RoleBadge(role));
    }
}

public class CreateUserViewModelTests
{
    private static CreateUserViewModel ValidModel() => new()
    {
        FullName = "Maria Cruz",
        Email = "maria@responde.com",
        Role = UserRole.Dispatcher,
        Password = "Str0ng#Pass",
        ConfirmPassword = "Str0ng#Pass"
    };

    [Fact]
    public void ValidUser_HasNoErrors()
    {
        Assert.Empty(ValidationHelper.Validate(ValidModel()));
    }

    [Fact]
    public void MissingName_IsRejected()
    {
        var model = ValidModel();
        model.FullName = "";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.FullName)));
    }

    [Fact]
    public void MalformedEmail_IsRejected()
    {
        var model = ValidModel();
        model.Email = "maria-at-responde";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Email)));
    }

    [Fact]
    public void MissingRole_IsRejected()
    {
        var model = ValidModel();
        model.Role = null;

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Role)));
    }

    [Fact]
    public void PasswordsThatDontMatch_AreRejected()
    {
        var model = ValidModel();
        model.ConfirmPassword = "Different#1";

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.ConfirmPassword)));
    }

    [Fact]
    public void RoleList_OffersAllThreeRoles()
    {
        var roles = new CreateUserViewModel().Roles.Select(r => r.Value).ToArray();

        Assert.Equal(new[] { "Dispatcher", "Responder", "Admin" }, roles);
    }
}

public class TeamFormViewModelTests
{
    [Fact]
    public void ValidTeam_HasNoErrors()
    {
        var model = new TeamFormViewModel { TeamName = "Delta Team", TeamDescription = "Medical response" };

        Assert.Empty(ValidationHelper.Validate(model));
    }

    [Fact]
    public void MissingName_IsRejected()
    {
        var model = new TeamFormViewModel { TeamName = "" };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.TeamName)));
    }

    [Fact]
    public void Description_Over255Characters_IsRejected()
    {
        var model = new TeamFormViewModel { TeamName = "Delta Team", TeamDescription = new string('a', 256) };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.TeamDescription)));
    }

    [Fact]
    public void AvailabilityIsLocked_OnlyWhileTheTeamHasOpenTickets()
    {
        Assert.False(new TeamFormViewModel { OpenAssignments = 0 }.AvailabilityLocked);
        Assert.True(new TeamFormViewModel { OpenAssignments = 2 }.AvailabilityLocked);
    }
}

public class EmergencyTypeFormViewModelTests
{
    [Fact]
    public void NewType_IsActiveByDefault()
    {
        Assert.True(new EmergencyTypeFormViewModel().IsActive);
    }

    [Fact]
    public void ValidType_HasNoErrors()
    {
        Assert.Empty(ValidationHelper.Validate(new EmergencyTypeFormViewModel { Name = "Fire" }));
    }

    [Fact]
    public void MissingName_IsRejected()
    {
        var model = new EmergencyTypeFormViewModel { Name = "" };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Name)));
    }

    [Fact]
    public void Name_Over50Characters_IsRejected()
    {
        var model = new EmergencyTypeFormViewModel { Name = new string('a', 51) };

        Assert.True(ValidationHelper.Validate(model).HasErrorFor(nameof(model.Name)));
    }
}
