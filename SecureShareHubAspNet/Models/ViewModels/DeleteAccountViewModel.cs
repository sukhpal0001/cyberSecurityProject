using System.ComponentModel.DataAnnotations;

namespace SecureShareHubAspNet.Models.ViewModels;

public class DeleteAccountViewModel
{
    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";
}
