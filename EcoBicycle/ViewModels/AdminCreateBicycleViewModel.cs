using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace EcoBicycle.ViewModels
{
    public class AdminCreateBicycleViewModel
    {
        [Required(ErrorMessage = "Bike name is required.")]
        [StringLength(100)]
        public string TenXe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a station.")]
        public string IdTram { get; set; } = string.Empty;

        public List<SelectListItem> Stations { get; set; } = new();
    }
}
