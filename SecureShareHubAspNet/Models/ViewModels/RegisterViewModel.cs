using System.ComponentModel.DataAnnotations;

namespace SecureShareHubAspNet.Models.ViewModels;

public class RegisterViewModel
{
    [Required, StringLength(50)]
    [RegularExpression(@"^[A-Za-z0-9_.-]{3,50}$", ErrorMessage = "Username can contain only letters, digits, dots, underscores, and hyphens.")]
    public string Username { get; set; } = "";

    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z0-9]).{8,}$",
        ErrorMessage = "Password must be at least 8 characters and include upper, lower, digit, and special characters.")]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(Password))]
    public string ConfirmPassword { get; set; } = "";
}
