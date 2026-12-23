using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Responde.Controllers;
using Responde.Data;
using Responde.Models;
using Responde.Tests.TestHelpers;
using SignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace Responde.Tests.Controllers;

public class AccountControllerTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeUserManager _users;
    private readonly FakeSignInManager _signIn;
    private readonly AccountController _controller;

    public AccountControllerTests()
    {
        _users = new FakeUserManager(_db);
        _signIn = new FakeSignInManager(_users);
        _controller = new AccountController(_signIn, _users, _db, NullLogger<AccountController>.Instance);

        var http = new DefaultHttpContext();
        _controller.ControllerContext.HttpContext = http;
        _controller.Url = new UrlHelper(new ActionContext(http, new RouteData(), new ActionDescriptor()));
    }

    private static IdentityUser<Guid> Staff() => new() { Id = Guid.NewGuid(), Email = "staff@test.com" };

    private static LoginViewModel Form(string? returnUrl = null) => new()
    {
        Email = " staff@test.com ",
        Password = "secret",
        ReturnUrl = returnUrl
    };

    private void SignInAs(params Claim[] claims) =>
        _controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

    private static void AssertRedirect(IActionResult result, string controller, string action)
    {
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(controller, redirect.ControllerName);
        Assert.Equal(action, redirect.ActionName);
    }

    [Fact]
    public void Login_Get_Anonymous_ShowsFormWithReturnUrl()
    {
        var view = Assert.IsType<ViewResult>(_controller.Login("/Admin"));

        Assert.Equal("/Admin", Assert.IsType<LoginViewModel>(view.Model).ReturnUrl);
    }

    [Theory]
    [InlineData("Admin", "Admin", "Index")]
    [InlineData("Dispatcher", "Dispatcher", "Overview")]
    [InlineData("Responder", "Responder", "Assignments")]
    public void Login_Get_SignedIn_RedirectsByRole(string role, string controller, string action)
    {
        SignInAs(new Claim(ClaimTypes.Role, role));

        AssertRedirect(_controller.Login((string?)null), controller, action);
    }

    [Theory]
    [InlineData("Admin", "Admin", "Index")]
    [InlineData("Dispatcher", "Dispatcher", "Overview")]
    [InlineData("Responder", "Responder", "Assignments")]
    [InlineData("None", "Home", "Index")]
    public async Task Login_Success_RedirectsByRoleAndLogs(string role, string controller, string action)
    {
        _users.User = Staff();
        _users.Roles.Add(role);

        AssertRedirect(await _controller.Login(Form()), controller, action);

        Assert.Equal("staff@test.com", _users.SearchedEmail);
        Assert.Equal("SignedIn", (await _db.AuditLogs.SingleAsync()).Action);
    }

    [Fact]
    public async Task Login_Success_FollowsLocalReturnUrl()
    {
        _users.User = Staff();

        var result = Assert.IsType<LocalRedirectResult>(await _controller.Login(Form("/Dispatcher/Teams")));

        Assert.Equal("/Dispatcher/Teams", result.Url);
    }

    [Fact]
    public async Task Login_Success_IgnoresExternalReturnUrl()
    {
        _users.User = Staff();

        AssertRedirect(await _controller.Login(Form("https://evil.example")), "Home", "Index");
    }

    [Theory]
    [InlineData(true)]   // wrong password
    [InlineData(false)]  // unknown email
    public async Task Login_BadCredentials_ShowsSameError(bool userExists)
    {
        _users.User = userExists ? Staff() : null;
        _signIn.Result = SignInResult.Failed;
        var form = Form();

        Assert.IsType<ViewResult>(await _controller.Login(form));

        Assert.Equal("Invalid email or password.", ErrorMessage());
        Assert.Empty(form.Password);
        Assert.Equal("SignInFailed", (await _db.AuditLogs.SingleAsync()).Action);
    }

    [Theory]
    [InlineData(true, "deactivated")]
    [InlineData(false, "Too many failed attempts")]
    public async Task Login_LockedOut_ExplainsWhy(bool deactivated, string expected)
    {
        _users.User = Staff();
        _users.User.LockoutEnd = deactivated
            ? AccountState.DeactivatedUntil
            : DateTimeOffset.UtcNow.AddMinutes(5);
        _signIn.Result = SignInResult.LockedOut;
        var form = Form();

        Assert.IsType<ViewResult>(await _controller.Login(form));

        Assert.Contains(expected, ErrorMessage());
        Assert.Empty(form.Password);
    }

    [Fact]
    public async Task Login_InvalidModel_DoesNotSearchForUser()
    {
        _controller.ModelState.AddModelError("Email", "Required");

        Assert.IsType<ViewResult>(await _controller.Login(Form()));

        Assert.Null(_users.SearchedEmail);
    }

    [Fact]
    public async Task Logout_SignsOutAndLogs()
    {
        var id = Guid.NewGuid();
        SignInAs(new Claim(ClaimTypes.NameIdentifier, id.ToString()));

        AssertRedirect(await _controller.Logout(), "Home", "Index");

        Assert.True(_signIn.SignedOut);
        var log = await _db.AuditLogs.SingleAsync();
        Assert.Equal("SignedOut", log.Action);
        Assert.Equal(id, log.UserId);
    }

    [Fact]
    public void AccessDenied_ShowsView() => Assert.IsType<ViewResult>(_controller.AccessDenied());

    private string ErrorMessage() => _controller.ModelState[string.Empty]!.Errors.Single().ErrorMessage;
}