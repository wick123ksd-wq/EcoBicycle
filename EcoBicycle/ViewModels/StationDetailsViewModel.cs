using System.Collections.Generic;

namespace EcoBicycle.ViewModels
{
    public class StationDetailsViewModel
    {
        public string IdTram { get; set; } = string.Empty;
        public string TenTram { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public int SucChua { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public int AvailableBikeCount { get; set; }
        public List<BicycleDto> Bicycles { get; set; } = new();
    }
}
