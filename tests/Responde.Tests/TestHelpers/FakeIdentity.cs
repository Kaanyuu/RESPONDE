using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Responde.Data;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Responde.Tests.TestHelpers;

// Stand-ins for Identity: each test decides what they return.
public class FakeUserManager(AppDbContext db) : UserManager<IdentityUser<Guid>>(
    new UserStore<IdentityUser<Guid>, IdentityRole<Guid>, AppDbContext, Guid>(db),
    null!, null!, null!, null!, null!, null!, null!,
    NullLogger<UserManager<IdentityUser<Guid>>>.Instance)
{
    public IdentityUser<Guid>? User { get; set; }
    public List<string> Roles { get; } = new();
    public string? SearchedEmail { get; private set; }

    public override Task<IdentityUser<Guid>?> FindByEmailAsync(string email)
    {
        SearchedEmail = email;
        return Task.FromResult(User);
    }

    public override Task<IList<string>> GetRolesAsync(IdentityUser<Guid> user) =>
        Task.FromResult<IList<string>>(Roles);
}

public class FakeSignInManager(FakeUserManager users) : SignInManager<IdentityUser<Guid>>(
    users,
    new HttpContextAccessor(),
    new UserClaimsPrincipalFactory<IdentityUser<Guid>>(users, Microsoft.Extensions.Options.Options.Create(new IdentityOptions())),
    null!,
    NullLogger<SignInManager<IdentityUser<Guid>>>.Instance,
    null!,
    null!)
{
    public SignInResult Result { get; set; } = SignInResult.Success;
    public bool SignedOut { get; private set; }

    public override Task<SignInResult> PasswordSignInAsync(
        IdentityUser<Guid> user, string password, bool isPersistent, bool lockoutOnFailure) =>
        Task.FromResult(Result);

    public override Task SignOutAsync()
    {
        SignedOut = true;
        return Task.CompletedTask;
    }
}