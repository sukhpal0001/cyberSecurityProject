namespace SecureShareHubAspNet.Models.Entities;

public class ShareLink
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FileId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public string Token { get; set; } = "";
    public DateTimeOffset ExpiresUtc { get; set; }
    public string PasswordHash { get; set; } = "";
    public string PasswordSalt { get; set; } = "";
    public bool CanDownload { get; set; }
    public DateTimeOffset? RevokedUtc { get; set; }
    public string AccessGrantToken { get; set; } = "";
    public DateTimeOffset? AccessGrantExpiresUtc { get; set; }
}
