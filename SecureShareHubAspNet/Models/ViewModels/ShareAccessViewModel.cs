using System.ComponentModel.DataAnnotations;

namespace SecureShareHubAspNet.Models.ViewModels;

public class ShareAccessViewModel
{
    public string Token { get; set; } = "";
    public string FileName { get; set; } = "";
    public bool RequiresPassword { get; set; }

    [DataType(DataType.Password)]
    public string Password { get; set; } = "";
}
