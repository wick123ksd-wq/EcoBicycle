using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace EcoBicycle.ViewModels
{
    public class ActiveRentalViewModel
    {
        public string RentalId { get; set; } = string.Empty;
        public string BikeName { get; set; } = string.Empty;
        public DateTime StartTimeUtc { get; set; }
        public decimal SavedHourlyPrice { get; set; }
    }

    public class ReturnIndexViewModel
    {
        public List<ActiveRentalViewModel> ActiveRentals { get; set; } = new();
        public string? ErrorMessage { get; set; }
    }

    public class ReturnRequestViewModel
    {
        [Required]
        [StringLength(36)]
        public string RentalId { get; set; } = string.Empty;
    }

    public class ReturnResultViewModel
    {
        public string RentalId { get; set; } = string.Empty;
        public string BikeName { get; set; } = string.Empty;
        public TimeSpan Duration { get; set; }
        public int BillableHours { get; set; }
        public decimal SavedHourlyPrice { get; set; }
        public decimal FinalFee { get; set; }
        public decimal WalletBalanceAfter { get; set; }
        public decimal DebtCreated { get; set; }
        public string RentalStatus { get; set; } = string.Empty;
        public string BikeStatus { get; set; } = string.Empty;
    }
}
