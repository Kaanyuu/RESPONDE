using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Responde.Models;

namespace Responde.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<IdentityUser<Guid>> _signInManager;
    private readonly UserManager<IdentityUser<Guid>> _userManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<IdentityUser<Guid>> signInManager,
        UserManager<IdentityUser<Guid>> userManager,
        ILogger<AccountController> logger)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectAfterLogin(returnUrl, User.IsInRole("Dispatcher"), User.IsInRole("Responder"));

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());

        if (user is not null)
        {
            var result = await _signInManager.PasswordSignInAsync(
                user, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                _logger.LogInformation("User {Email} signed in", user.Email);
                var roles = await _userManager.GetRolesAsync(user);
                return RedirectAfterLogin(model.ReturnUrl, roles.Contains("Dispatcher"), roles.Contains("Responder"));
            }

            if (result.IsLockedOut)
            {
                _logger.LogWarning("User {Email} is locked out", user.Email);
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Please try again in a few minutes.");
                model.Password = string.Empty;
                return View(model);
            }
        }

        ModelState.AddModelError(string.Empty, "Invalid email or password.");
        model.Password = string.Empty;
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectAfterLogin(string? returnUrl, bool isDispatcher, bool isResponder)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        if (isDispatcher)
            return RedirectToAction("Overview", "Dispatcher");

        if (isResponder)
            return RedirectToAction("Assignments", "Responder");

        return RedirectToAction("Index", "Home");
    }
}