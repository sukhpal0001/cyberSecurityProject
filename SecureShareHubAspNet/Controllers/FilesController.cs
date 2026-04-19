using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SecureShareHubAspNet.Models.Entities;
using SecureShareHubAspNet.Models.ViewModels;
using SecureShareHubAspNet.Services;

namespace SecureShareHubAspNet.Controllers;

[Authorize]
public class FilesController(AppDataStore store, FileEncryptionService encryptionService, PasswordService passwordService) : Controller
{
    private static readonly HashSet<string> AllowedExtensions = [".pdf", ".docx", ".png", ".jpg", ".jpeg", ".txt"];
    private static readonly HashSet<string> AllowedContentTypes =
    [
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "image/png",
        "image/jpeg",
        "text/plain"
    ];
    private const long MaxUploadBytes = 10 * 1024 * 1024;
    private const int ShareAccessMinutes = 15;

    [HttpPost]
    [ActionName("Upload")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadFile([Bind(Prefix = "Upload")] UploadFileViewModel uploadModel)
    {
        var user = store.FindUserById(User.GetUserId());
        if (user is null)
        {
            return RedirectToAction("Login", "Account");
        }

        if (!ModelState.IsValid || uploadModel.File is null)
        {
            TempData["Flash"] = "Please choose a file.";
            return RedirectToAction("Index", "Home");
        }

        var extension = Path.GetExtension(uploadModel.File.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            Audit(user, "upload_rejected", uploadModel.File.FileName, $"Blocked by extension allowlist: {extension}.");
            TempData["Flash"] = $"Upload rejected: '{extension}' files are not allowed. Allowed types: {string.Join(", ", AllowedExtensions)}.";
            return RedirectToAction("Index", "Home");
        }

        if (!AllowedContentTypes.Contains(uploadModel.File.ContentType))
        {
            Audit(user, "upload_rejected", uploadModel.File.FileName, $"Blocked by MIME allowlist: {uploadModel.File.ContentType}.");
            TempData["Flash"] = $"Upload rejected: MIME type '{uploadModel.File.ContentType}' is not allowed.";
            return RedirectToAction("Index", "Home");
        }

        if (uploadModel.File.Length > MaxUploadBytes)
        {
            Audit(user, "upload_rejected", uploadModel.File.FileName, $"Blocked by size limit: {uploadModel.File.Length} bytes.");
            TempData["Flash"] = $"Upload rejected: file size exceeds 10 MB. Selected file size: {uploadModel.File.Length / (1024.0 * 1024.0):0.##} MB.";
            return RedirectToAction("Index", "Home");
        }

        await using var stream = uploadModel.File.OpenReadStream();
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        var encrypted = encryptionService.Encrypt(ms.ToArray());
        var storedName = AppDataStore.NewStoredName(uploadModel.File.FileName);
        await System.IO.File.WriteAllBytesAsync(Path.Combine(store.PrivateStoragePath, storedName), encrypted);

        var file = store.AddFile(new StoredFile
        {
            OwnerUserId = user.Id,
            OriginalName = InputSanitizer.NormalizeDisplayName(uploadModel.OriginalName, Path.GetFileName(uploadModel.File.FileName)),
            StoredName = storedName,
            ContentType = uploadModel.File.ContentType,
            SizeBytes = uploadModel.File.Length
        });

        Audit(user, "upload_success", file.OriginalName, $"File stored as {storedName}.");
        TempData["Flash"] = "File uploaded and encrypted successfully.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public async Task<IActionResult> Download(Guid id)
    {
        var user = store.FindUserById(User.GetUserId());
        var file = store.FindFile(id);
        if (user is null || file is null)
        {
            return NotFound();
        }

        if (file.OwnerUserId != user.Id && !user.IsAdmin)
        {
            Audit(user, "idor_blocked", id.ToString(), "Unauthorized file download attempt.");
            return Forbid();
        }

        var path = Path.Combine(store.PrivateStoragePath, file.StoredName);
        var blob = await System.IO.File.ReadAllBytesAsync(path);
        var plaintext = encryptionService.Decrypt(blob);
        Audit(user, "download_success", file.OriginalName, "Authorized download.");
        return File(plaintext, file.ContentType, file.OriginalName);
    }

    [HttpGet]
    public IActionResult Share(Guid id)
    {
        var file = RequireOwnedFile(id, out var user);
        if (file is null || user is null)
        {
            return Forbid();
        }

        return View(new ShareFileViewModel { FileId = file.Id, FileName = file.OriginalName });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Share(ShareFileViewModel model)
    {
        var file = RequireOwnedFile(model.FileId, out var user);
        if (file is null || user is null)
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            model.FileName = file.OriginalName;
            return View(model);
        }

        var share = new ShareLink
        {
            FileId = file.Id,
            CreatedByUserId = user.Id,
            Token = AppDataStore.NewToken(),
            ExpiresUtc = DateTimeOffset.UtcNow.AddHours(model.ExpiresInHours),
            CanDownload = model.CanDownload
        };

        if (!string.IsNullOrWhiteSpace(model.Password))
        {
            var (hash, salt) = passwordService.HashPassword(model.Password);
            share.PasswordHash = hash;
            share.PasswordSalt = salt;
        }

        share = store.AddShareLink(share);
        Audit(user, "share_created", file.OriginalName, $"Token {share.Token} created.");
        ViewBag.ShareUrl = Url.Action("AccessShare", "Files", new { token = share.Token }, Request.Scheme);
        return View("ShareCreated", share);
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessShare(string token)
    {
        var share = store.FindShareLinkByToken(token);
        if (!ShareIsActive(share, out var file))
        {
            return NotFound();
        }

        if (!string.IsNullOrEmpty(share!.PasswordHash))
        {
            return View("SharePassword", new ShareAccessViewModel
            {
                Token = token,
                FileName = file!.OriginalName,
                RequiresPassword = true
            });
        }

        return View("ShareReady", share);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult AccessShare(ShareAccessViewModel model)
    {
        var share = store.FindShareLinkByToken(model.Token);
        if (!ShareIsActive(share, out var file))
        {
            return NotFound();
        }

        if (string.IsNullOrEmpty(share!.PasswordHash) || passwordService.VerifyPassword(model.Password, share.PasswordHash, share.PasswordSalt))
        {
            GrantShareAccess(share);
            return View("ShareReady", share);
        }

        ModelState.AddModelError(nameof(model.Password), "Password incorrect.");
        model.FileName = file!.OriginalName;
        model.RequiresPassword = true;
        Audit(null, "share_password_failed", model.Token, "Incorrect share-link password.");
        return View("SharePassword", model);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ViewShared(string token)
    {
        var share = store.FindShareLinkByToken(token);
        if (!ShareIsActive(share, out var file) || share is null || file is null || !ShareAccessAllowed(share))
        {
            return NotFound();
        }

        var blob = await System.IO.File.ReadAllBytesAsync(Path.Combine(store.PrivateStoragePath, file.StoredName));
        var plaintext = encryptionService.Decrypt(blob);
        Audit(null, "share_viewed", file.OriginalName, $"Token {token} used for inline view.");
        return File(plaintext, file.ContentType);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> DownloadShared(string token)
    {
        var share = store.FindShareLinkByToken(token);
        if (!ShareIsActive(share, out var file) || share is null || file is null || !share.CanDownload || !ShareAccessAllowed(share))
        {
            return NotFound();
        }

        var blob = await System.IO.File.ReadAllBytesAsync(Path.Combine(store.PrivateStoragePath, file.StoredName));
        var plaintext = encryptionService.Decrypt(blob);
        Audit(null, "share_downloaded", file.OriginalName, $"Token {token} used.");
        return File(plaintext, file.ContentType, file.OriginalName);
    }

    private StoredFile? RequireOwnedFile(Guid fileId, out AppUser? user)
    {
        user = store.FindUserById(User.GetUserId());
        var file = store.FindFile(fileId);
        if (user is null || file is null)
        {
            return null;
        }

        return file.OwnerUserId == user.Id || user.IsAdmin ? file : null;
    }

    private bool ShareIsActive(ShareLink? share, out StoredFile? file)
    {
        file = null;
        if (share is null || share.RevokedUtc is not null || share.ExpiresUtc <= DateTimeOffset.UtcNow)
        {
            return false;
        }

        file = store.FindFile(share.FileId);
        return file is not null;
    }

    private void GrantShareAccess(ShareLink share)
    {
        if (string.IsNullOrEmpty(share.PasswordHash))
        {
            return;
        }

        share.AccessGrantToken = AppDataStore.NewToken();
        share.AccessGrantExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(ShareAccessMinutes);
        store.UpdateShareLink(share);
        Response.Cookies.Append(
            ShareCookieName(share.Token),
            share.AccessGrantToken,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Expires = share.AccessGrantExpiresUtc
            });
    }

    private bool ShareAccessAllowed(ShareLink share)
    {
        if (string.IsNullOrEmpty(share.PasswordHash))
        {
            return true;
        }

        var grantToken = Request.Cookies[ShareCookieName(share.Token)];
        return !string.IsNullOrWhiteSpace(grantToken)
            && share.AccessGrantExpiresUtc.HasValue
            && share.AccessGrantExpiresUtc > DateTimeOffset.UtcNow
            && string.Equals(grantToken, share.AccessGrantToken, StringComparison.Ordinal);
    }

    private static string ShareCookieName(string token) => $"SecureShareHub.Share.{token}";

    private void Audit(AppUser? user, string action, string target, string details)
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
