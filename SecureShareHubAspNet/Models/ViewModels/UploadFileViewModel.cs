using System.ComponentModel.DataAnnotations;

namespace SecureShareHubAspNet.Models.ViewModels;

public class UploadFileViewModel
{
    [Display(Name = "Display name")]
    public string OriginalName { get; set; } = "";

    [Required]
    public IFormFile? File { get; set; }
}
