namespace EcoBicycle.ViewModels;

public sealed class AdminPricingPolicyListItemViewModel
{
    public string IdChinhSach { get; init; } = null!;
    public decimal DonGiaGio { get; init; }
    public DateTime NgayBatDau { get; init; }
    public DateTime? NgayKetThuc { get; init; }
    public string TrangThai { get; init; } = null!;

    public static string ClassifyStatus(DateTime startUtc, DateTime? endUtc, DateTime nowUtc) =>
        startUtc > nowUtc
            ? "UPCOMING"
            : endUtc.HasValue && endUtc.Value < nowUtc
                ? "EXPIRED"
                : "EFFECTIVE";
}
