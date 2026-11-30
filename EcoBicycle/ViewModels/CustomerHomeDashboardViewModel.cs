namespace EcoBicycle.ViewModels;

public sealed class CustomerHomeDashboardViewModel
{
    public string CustomerName { get; init; } = string.Empty;
    public decimal? WalletBalance { get; init; }
    public decimal OutstandingDebt { get; init; }
    public CustomerHomeStationViewModel? Station { get; init; }
    public CustomerHomeActiveRentalViewModel? ActiveRental { get; init; }
}

public sealed class CustomerHomeStationViewModel
{
    public string IdTram { get; init; } = string.Empty;
    public string TenTram { get; init; } = string.Empty;
    public string DiaChi { get; init; } = string.Empty;
    public int AvailableBikeCount { get; init; }
    public int FreeDockingSlotCount { get; init; }
}

public sealed class CustomerHomeActiveRentalViewModel
{
    public string RentalId { get; init; } = string.Empty;
    public string BicycleName { get; init; } = string.Empty;
    public DateTime StartTimeUtc { get; init; }
    public decimal SavedHourlyPrice { get; init; }
    public string Status { get; init; } = string.Empty;
}
