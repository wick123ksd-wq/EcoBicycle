namespace EcoBicycle.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalCustomers { get; set; }
        public int TotalStations { get; set; }
        public int ActiveStations { get; set; }
        public int TotalBicycles { get; set; }
        public int AvailableBicycles { get; set; }
        public int RentedBicycles { get; set; }
        public int ActiveRentals { get; set; }
        public int EffectivePricingPolicies { get; set; }
    }
}
