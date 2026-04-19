using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SecureShareHubAspNet.Models.Entities;
using SecureShareHubAspNet.Models.ViewModels;
using SecureShareHubAspNet.Services;

namespace SecureShareHubAspNet.Controllers;

[Authorize(Policy = "AdminOnly")]
public class AdminController(AppDataStore store) : Controller
{
    public IActionResult AuditLog()
    {
        var logs = store.AuditLogs().Take(200).ToList();
        return View(logs);
    }

    public IActionResult Users()
    {
        return View(new AdminUsersViewModel
        {
            Users = store.Users(),
            CurrentAdminId = User.GetUserId()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UnlockUser(Guid id)
    {
        var user = store.FindUserById(id);
        if (user is null)
        {
            return NotFound();
        }

        user.FailedLoginCount = 0;
        user.LockoutEndUtc = null;
        store.UpdateUser(user);
        Audit("admin_unlock_user", user.Username, "Admin cleared the account lockout state.");
        TempData["Flash"] = $"Unlocked {user.Username}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ToggleAdmin(Guid id)
    {
        var user = store.FindUserById(id);
        if (user is null)
        {
            return NotFound();
        }

        if (user.Id == User.GetUserId())
        {
            TempData["Flash"] = "You cannot change your own admin role from this page.";
            return RedirectToAction(nameof(Users));
        }

        user.IsAdmin = !user.IsAdmin;
        store.UpdateUser(user);
        Audit("admin_role_changed", user.Username, user.IsAdmin ? "Granted admin role." : "Removed admin role.");
        TempData["Flash"] = $"Updated {user.Username}.";
        return RedirectToAction(nameof(Users));
    }

    private void Audit(string action, string target, string details)
    {
        store.AddAudit(new AuditLogEntry
        {
            UserId = User.GetUserId(),
            Username = User.Identity?.Name ?? "admin",
            Action = action,
            Target = target,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
            Details = details
        });
    }
}
