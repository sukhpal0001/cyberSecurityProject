using System.ComponentModel.DataAnnotations;

namespace SecureShareHubAspNet.Models.ViewModels;

public class ShareFileViewModel
{
    public Guid FileId { get; set; }
    public string FileName { get; set; } = "";

    [Range(1, 168)]
    public int ExpiresInHours { get; set; } = 24;

    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    public bool CanDownload { get; set; } = true;
}
