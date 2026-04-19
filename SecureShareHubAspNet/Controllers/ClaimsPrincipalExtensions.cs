using System.Security.Claims;

namespace SecureShareHubAspNet.Controllers;

public static class ClaimsPrincipalExtensions
{
    public const string SessionIdClaimType = "session_id";

    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out var userId) ? userId : Guid.Empty;
    }

    public static Guid GetSessionId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(SessionIdClaimType);
        return Guid.TryParse(raw, out var sessionId) ? sessionId : Guid.Empty;
    }
}
