using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SecureShareHubAspNet.Models.Entities;
using SecureShareHubAspNet.Models.ViewModels;
using SecureShareHubAspNet.Services;

namespace SecureShareHubAspNet.Controllers;

public class AccountController(AppDataStore store, PasswordService passwordService) : Controller
{
    private static readonly TimeSpan SessionTimeout = TimeSpan.FromMinutes(30);

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Register(RegisterViewModel model)
    {
        model.Username = InputSanitizer.NormalizeUsername(model.Username);
        model.Email = model.Email.Trim();

        if (store.FindUserByUsername(model.Username) is not null)
        {
            ModelState.AddModelError(nameof(model.Username), "That username already exists.");
        }

        if (store.Users().Any(x => string.Equals(x.Email, model.Email, StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(nameof(model.Email), "That email is already registered.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var (hash, salt) = passwordService.HashPassword(model.Password);
        var user = store.CreateUser(model.Username, model.Email.ToLowerInvariant(), hash, salt);
        AddAudit(user, "registration_success", user.Username, "User account created.");
        TempData["Flash"] = user.IsAdmin
            ? "Account created. Since you're the first user, you were made the admin."
            : "Account created. Please sign in.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Login() => View(new LoginViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        model.Username = InputSanitizer.NormalizeUsername(model.Username);

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = store.FindUserByUsername(model.Username.Trim());
        if (user is null)
        {
            AddAudit(null, "login_failed", model.Username, "Unknown username.");
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc > DateTimeOffset.UtcNow)
        {
            ModelState.AddModelError(string.Empty, "This account is temporarily locked. Please wait and try again.");
            AddAudit(user, "login_locked", user.Username, "Account lockout enforced.");
            return View(model);
        }

        if (!passwordService.VerifyPassword(model.Password, user.PasswordHash, user.PasswordSalt))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEndUtc = DateTimeOffset.UtcNow.AddMinutes(15);
                user.FailedLoginCount = 0;
            }
            store.UpdateUser(user);
            AddAudit(user, "login_failed", user.Username, "Password verification failed.");
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        if (!user.PasswordHash.StartsWith("$2", StringComparison.Ordinal))
        {
            var (upgradedHash, upgradedSalt) = passwordService.HashPassword(model.Password);
            user.PasswordHash = upgradedHash;
            user.PasswordSalt = upgradedSalt;
        }
        store.UpdateUser(user);
        await SignInUserAsync(user);
        AddAudit(user, "login_success", user.Username, "User signed in.");
        return RedirectToAction("Index", "Home");
    }

    [Authorize]
    public async Task<IActionResult> Logout()
    {
        store.DeleteSession(User.GetSessionId());
        AddAudit(store.FindUserById(User.GetUserId()), "logout", User.Identity?.Name ?? "", "User signed out.");
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Flash"] = "You have been logged out.";
        return RedirectToAction(nameof(Login));
    }

    [Authorize]
    [HttpGet]
    public IActionResult DeleteAccount() => View(new DeleteAccountViewModel());

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAccount(DeleteAccountViewModel model)
    {
        var user = store.FindUserById(User.GetUserId());
        if (user is null)
        {
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!passwordService.VerifyPassword(model.Password, user.PasswordHash, user.PasswordSalt))
        {
            ModelState.AddModelError(nameof(model.Password), "Password confirmation failed.");
            return View(model);
        }

        AddAudit(user, "account_deleted", user.Username, "User deleted their account.");
        store.DeleteUser(user.Id);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["Flash"] = "Your account, files, and share links were deleted.";
        return RedirectToAction(nameof(Register));
    }

    private async Task SignInUserAsync(AppUser user)
    {
        var session = store.CreateSession(user.Id, SessionTimeout);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, user.IsAdmin ? "Admin" : "User"),
            new(ClaimsPrincipalExtensions.SessionIdClaimType, session.Id.ToString())
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = false,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(SessionTimeout),
                AllowRefresh = true
            });
    }

    private void AddAudit(AppUser? user, string action, string target, string details)
    {
        store.AddAudit(new AuditLogEntry
        {
            UserId = user?.Id,
            Username = user?.Username ?? "anonymous",
            Action = action,
            Target = target,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            Details = details
        });
    }
}
