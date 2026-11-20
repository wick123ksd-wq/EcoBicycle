namespace EcoBicycle.ViewModels
{
    public class StationItemDto
    {
        public string IdTram { get; set; } = string.Empty;
        public string TenTram { get; set; } = string.Empty;
        public string DiaChi { get; set; } = string.Empty;
        public int AvailableBikeCount { get; set; }
    }
}
