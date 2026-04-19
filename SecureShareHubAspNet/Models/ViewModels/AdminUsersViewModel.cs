using SecureShareHubAspNet.Models.Entities;

namespace SecureShareHubAspNet.Models.ViewModels;

public class AdminUsersViewModel
{
    public required IReadOnlyList<AppUser> Users { get; set; }
    public required Guid CurrentAdminId { get; set; }
}
