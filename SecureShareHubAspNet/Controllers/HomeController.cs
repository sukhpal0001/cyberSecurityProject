using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SecureShareHubAspNet.Models;
using SecureShareHubAspNet.Models.ViewModels;
using SecureShareHubAspNet.Services;

namespace SecureShareHubAspNet.Controllers;

public class HomeController(AppDataStore store) : Controller
{
    [Authorize]
    public IActionResult Index(string? q)
    {
        var user = store.FindUserById(User.GetUserId());
        if (user is null)
        {
            return RedirectToAction("Login", "Account");
        }

        var searchQuery = InputSanitizer.NormalizeSearchTerm(q ?? string.Empty);
        var files = string.IsNullOrWhiteSpace(searchQuery)
            ? user.IsAdmin
                ? store.Files().OrderByDescending(x => x.CreatedUtc).ToList()
                : store.Files().Where(x => x.OwnerUserId == user.Id).OrderByDescending(x => x.CreatedUtc).ToList()
            : store.SearchFiles(user.IsAdmin ? null : user.Id, searchQuery).ToList();

        return View(new DashboardViewModel
        {
            CurrentUser = user,
            Files = files,
            SearchQuery = searchQuery
        });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

    public IActionResult AccessDenied() => View();
}
