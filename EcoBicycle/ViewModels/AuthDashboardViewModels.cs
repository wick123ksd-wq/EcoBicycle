using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;

namespace EcoBicycle.ViewModels
{


    public class LoginViewModel
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }

        public List<string> Errors { get; set; } = new();
    }

    public class RegisterViewModel
    {
        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(255)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(20)]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;

        public List<string> Errors { get; set; } = new();
    }

    public class RecentActivityDto
    {
        public System.DateTime Timestamp { get; set; }
        public string Type { get; set; } = string.Empty; // Rental, Return, TopUp, DebtPayment
        public string Description { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class DashboardViewModel
    {
        public decimal WalletBalance { get; set; }
        public decimal OutstandingDebt { get; set; }
        public int ActiveRentalCount { get; set; }
        public List<RecentActivityDto> RecentActivities { get; set; } = new();
    }
}
