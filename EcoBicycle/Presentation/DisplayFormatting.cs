using System.Globalization;

namespace EcoBicycle.Presentation;

public readonly record struct StatusDisplay(string Label, string BadgeClass);

/// <summary>
/// Formatting helpers for user-facing dates and internal status codes.
/// Database timestamps are written as UTC. SQL Server datetime materializes
/// without DateTime.Kind, so Unspecified values are treated as UTC here.
/// </summary>
public static class DisplayFormatting
{
    private static readonly TimeZoneInfo VietnamTimeZone = CreateVietnamTimeZone();
    private static readonly CultureInfo GregorianCulture = CreateGregorianCulture();

    public static string VietnamDateTime(DateTime value)
    {
        var utcValue = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => DateTime.SpecifyKind(value, DateTimeKind.Utc),
            _ => throw new ArgumentOutOfRangeException(nameof(value))
        };

        var vietnamValue = TimeZoneInfo.ConvertTimeFromUtc(utcValue, VietnamTimeZone);
        return vietnamValue.ToString("yyyy-MM-dd HH:mm", GregorianCulture);
    }

    public static string GregorianYear(DateTime value) => value.ToString("yyyy", GregorianCulture);

    public static StatusDisplay TopUpRequestStatus(string? value) => Map(value,
        ("PENDING", "Đang chờ", "text-bg-warning"),
        ("APPROVED", "Đã duyệt", "text-bg-success"),
        ("REJECTED", "Từ chối", "text-bg-danger"));

    public static StatusDisplay FinancialStatus(string? value) => Map(value,
        ("COMPLETED", "Hoàn thành", "text-bg-success"),
        ("SIMULATED", "Giao dịch mô phỏng", "text-bg-info"));

    public static StatusDisplay DebtStatus(string? value) => Map(value,
        ("UNPAID", "Chưa thanh toán", "text-bg-warning"),
        ("PAID", "Đã thanh toán", "text-bg-success"));

    public static StatusDisplay RentalStatus(string? value) => Map(value,
        ("ACTIVE", "Đang thuê", "text-bg-primary"),
        ("COMPLETED", "Hoàn thành", "text-bg-success"));

    public static StatusDisplay BicycleStatus(string? value) => Map(value,
        ("AVAILABLE", "Có thể thuê", "text-bg-success"),
        ("RENTED", "Đang được thuê", "text-bg-warning"),
        ("BROKEN", "Xe bị hỏng", "text-bg-danger"),
        ("SUSPENDED", "Tạm ngưng cho thuê", "text-bg-secondary"));

    public static StatusDisplay StationStatus(string? value) => Map(value,
        ("ACTIVE", "Đang hoạt động", "text-bg-success"),
        ("INACTIVE", "Ngừng hoạt động", "text-bg-secondary"));

    public static StatusDisplay TransactionType(string? value) => Map(value,
        ("TOPUP", "Nạp tiền", "text-bg-primary"),
        ("TEST_CREDIT", "Nạp thử", "text-bg-info"),
        ("RETURN", "Phí trả xe", "text-bg-secondary"),
        ("DEBT_PAYMENT", "Thanh toán nợ", "text-bg-secondary"));

    private static StatusDisplay Map(string? value, params (string Code, string Label, string CssClass)[] mappings)
    {
        var match = mappings.FirstOrDefault(item =>
            string.Equals(item.Code, value, StringComparison.OrdinalIgnoreCase));

        return match.Code is null
            ? new StatusDisplay("Không xác định", "text-bg-secondary")
            : new StatusDisplay(match.Label, match.CssClass);
    }

    private static TimeZoneInfo CreateVietnamTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
    }

    private static CultureInfo CreateGregorianCulture()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.Calendar = new GregorianCalendar();
        return CultureInfo.ReadOnly(culture);
    }
}
