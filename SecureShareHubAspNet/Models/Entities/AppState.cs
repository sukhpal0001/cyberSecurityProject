namespace SecureShareHubAspNet.Models.Entities;

public class AppState
{
    public List<AppUser> Users { get; set; } = [];
    public List<StoredFile> Files { get; set; } = [];
    public List<ShareLink> ShareLinks { get; set; } = [];
    public List<AuditLogEntry> AuditLogs { get; set; } = [];
}
