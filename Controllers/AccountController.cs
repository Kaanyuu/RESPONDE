using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Responde.Data;
using Responde.Models;

namespace Responde.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<IdentityUser<Guid>> _signInManager;
    private readonly UserManager<IdentityUser<Guid>> _userManager;
    private readonly AppDbContext _db;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<IdentityUser<Guid>> signInManager,
        UserManager<IdentityUser<Guid>> userManager,
        AppDbContext db,
        ILogger<AccountController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectAfterLogin(returnUrl, User.IsInRole("Dispatcher"), User.IsInRole("Responder"), User.IsInRole("Admin"));

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var email = model.Email.Trim();
        var user = await _userManager.FindByEmailAsync(email);

        if (user is not null)
        {
            var result = await _signInManager.PasswordSignInAsync(
                user, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                _logger.LogInformation("User {Email} signed in", user.Email);
                await LogAsync(user.Id, "SignedIn", null);

                var roles = await _userManager.GetRolesAsync(user);
                return RedirectAfterLogin(model.ReturnUrl,
                    roles.Contains("Dispatcher"), roles.Contains("Responder"), roles.Contains("Admin"));
            }

            if (result.IsLockedOut)
            {
                var deactivated = AccountState.IsDeactivated(user.LockoutEnd);
                _logger.LogWarning("User {Email} is locked out (deactivated: {Deactivated})", user.Email, deactivated);
                await LogAsync(user.Id, "SignInFailed",
                    deactivated ? "Account is deactivated" : "Account locked after too many failed attempts");

                ModelState.AddModelError(string.Empty, deactivated
                    ? "This account has been deactivated. Please contact an administrator."
                    : "Too many failed attempts. Please try again in a few minutes.");
                model.Password = string.Empty;
                return View(model);
            }
        }

        await LogAsync(user?.Id, "SignInFailed", $"Wrong email or password (email entered: {Shorten(email)})");

        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        model.Password = string.Empty;
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        Guid? userId = Guid.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null;

        await _signInManager.SignOutAsync();
        if (userId is not null) await LogAsync(userId, "SignedOut", null);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectAfterLogin(string? returnUrl, bool isDispatcher, bool isResponder, bool isAdmin)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        if (isAdmin)
            return RedirectToAction("Index", "Admin");

        if (isDispatcher)
            return RedirectToAction("Overview", "Dispatcher");

        if (isResponder)
            return RedirectToAction("Assignments", "Responder");

        return RedirectToAction("Index", "Home");
    }

    private async Task LogAsync(Guid? userId, string action, string? details)
    {
        try
        {
            _db.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                Action = action,
                EntityName = "User",
                EntityId = userId?.ToString(),
                Details = details
            });
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write audit log entry {Action}", action);
        }
    }

    private static string Shorten(string value) => value.Length <= 60 ? value : value[..60] + "...";
}