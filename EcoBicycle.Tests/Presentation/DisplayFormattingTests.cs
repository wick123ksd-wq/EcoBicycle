using EcoBicycle.Presentation;
using Xunit;

namespace EcoBicycle.Tests.Presentation;

public sealed class DisplayFormattingTests
{
    [Fact]
    public void VietnamDateTime_FormatsUtcAsGregorianLocalTime()
    {
        var utc = new DateTime(2026, 11, 27, 12, 34, 0, DateTimeKind.Utc);

        Assert.Equal("2026-11-27 19:34", DisplayFormatting.VietnamDateTime(utc));
    }

    [Fact]
    public void VietnamDateTime_TreatsSqlMaterializedUnspecifiedValueAsUtc()
    {
        var unspecified = new DateTime(2026, 11, 27, 12, 34, 0, DateTimeKind.Unspecified);

        Assert.Equal("2026-11-27 19:34", DisplayFormatting.VietnamDateTime(unspecified));
    }

    [Fact]
    public void VietnamDateTime_ConvertsLocalValueOnceToVietnamTime()
    {
        var utc = new DateTime(2026, 11, 27, 12, 34, 0, DateTimeKind.Utc);
        var local = utc.ToLocalTime();

        Assert.Equal(DisplayFormatting.VietnamDateTime(utc), DisplayFormatting.VietnamDateTime(local));
    }

    [Fact]
    public void GregorianYear_UsesGregorianCalendar()
    {
        Assert.Equal("2026", DisplayFormatting.GregorianYear(new DateTime(2026, 11, 27)));
    }

    [Theory]
    [InlineData("PENDING", "Đang chờ")]
    [InlineData("APPROVED", "Đã duyệt")]
    [InlineData("REJECTED", "Từ chối")]
    public void TopUpRequestStatus_MapsInternalCodeToVietnameseLabel(string code, string expectedLabel)
    {
        Assert.Equal(expectedLabel, DisplayFormatting.TopUpRequestStatus(code).Label);
    }

    [Theory]
    [InlineData("UNPAID", "Chưa thanh toán")]
    [InlineData("PAID", "Đã thanh toán")]
    public void DebtStatus_MapsInternalCodeToVietnameseLabel(string code, string expectedLabel)
    {
        Assert.Equal(expectedLabel, DisplayFormatting.DebtStatus(code).Label);
    }

    [Theory]
    [InlineData("AVAILABLE", "Có thể thuê")]
    [InlineData("RENTED", "Đang được thuê")]
    [InlineData("BROKEN", "Xe bị hỏng")]
    [InlineData("SUSPENDED", "Tạm ngưng cho thuê")]
    public void BicycleStatus_MapsSupportedStatesToVietnameseLabels(string code, string expectedLabel)
    {
        Assert.Equal(expectedLabel, DisplayFormatting.BicycleStatus(code).Label);
    }
}
