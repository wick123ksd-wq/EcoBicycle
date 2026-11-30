using System;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace EcoBicycle.ViewModels
{
    public class RentalCreateViewModel
    {
        [Required]
        [StringLength(36)]
        public string BikeId { get; set; } = string.Empty;

        [BindNever]
        public string BikeName { get; set; } = string.Empty;

        [BindNever]
        public string StationId { get; set; } = string.Empty;
    }

    public class RentalResultViewModel
    {
        public string RentalId { get; set; } = string.Empty;
        public string BikeId { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime StartTimeUtc { get; set; }
        public decimal HourlyPrice { get; set; }
    }

    public class RentalQrViewModel
    {
        [Required]
        [StringLength(255)]
        public string QrToken { get; set; } = string.Empty;

        [BindNever]
        public string BikeName { get; set; } = string.Empty;

        [BindNever]
        public string StationName { get; set; } = string.Empty;

        [BindNever]
        public string BikeStatus { get; set; } = string.Empty;

        [BindNever]
        public string StationStatus { get; set; } = string.Empty;

        [BindNever]
        public bool CanConfirm { get; set; }

        [BindNever]
        public decimal? CurrentHourlyPrice { get; set; }
    }
}
