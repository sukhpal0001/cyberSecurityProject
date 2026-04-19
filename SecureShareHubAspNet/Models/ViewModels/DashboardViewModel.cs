using SecureShareHubAspNet.Models.Entities;

namespace SecureShareHubAspNet.Models.ViewModels;

public class DashboardViewModel
{
    public required AppUser CurrentUser { get; set; }
    public required IReadOnlyList<StoredFile> Files { get; set; }
    public string SearchQuery { get; set; } = "";
    public UploadFileViewModel Upload { get; set; } = new();
}
