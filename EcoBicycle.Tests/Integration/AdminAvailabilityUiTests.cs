using System.Net;
using EcoBicycle.Data;
using EcoBicycle.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EcoBicycle.Tests.Integration;

public sealed class AdminAvailabilityUiTests
{
    [Fact]
    public async Task AdminDashboardAndBicycleListOnlyMarkBikesAtActiveStationsAsRentable()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            context.TramXes.AddRange(
                new TramXe { IdTram = "admin-active-station", TenTram = "Admin Active Station", DiaChi = "Active address", SucChua = 1, TrangThai = "ACTIVE" },
                new TramXe { IdTram = "admin-inactive-station", TenTram = "Admin Inactive Station", DiaChi = "Inactive address", SucChua = 1, TrangThai = "INACTIVE" });
            context.XeDaps.AddRange(
                new XeDap { IdXe = "admin-active-bike", IdTram = "admin-active-station", MaQr = "ADMIN-ACTIVE-QR", TenXe = "Admin Active Bike", TrangThai = "AVAILABLE" },
                new XeDap { IdXe = "admin-inactive-bike", IdTram = "admin-inactive-station", MaQr = "ADMIN-INACTIVE-QR", TenXe = "Admin Inactive Bike", TrangThai = "AVAILABLE" });
            await context.SaveChangesAsync();
        }

        using var admin = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        admin.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "admin");

        var dashboardResponse = await admin.GetAsync("/Admin/Index");
        var dashboardHtml = await dashboardResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, dashboardResponse.StatusCode);
        Assert.Contains("data-admin-metric=\"rentable-bicycles\">1</span>", dashboardHtml);

        var bicyclesResponse = await admin.GetAsync("/Admin/Bicycles");
        var bicyclesHtml = WebUtility.HtmlDecode(await bicyclesResponse.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, bicyclesResponse.StatusCode);
        Assert.Contains("Admin Active Bike", bicyclesHtml);
        Assert.Contains("Có thể thuê", bicyclesHtml);
        Assert.Contains("Admin Inactive Bike", bicyclesHtml);
        Assert.Contains("Không thể thuê: trạm ngừng hoạt động", bicyclesHtml);
        Assert.Contains("admin-mobile-card-table admin-bicycle-table", bicyclesHtml);
        Assert.Contains("data-label=\"Tên xe\"", bicyclesHtml);
        Assert.Contains("Xem mã xe", bicyclesHtml);
        Assert.Contains("Xem mã QR dạng văn bản", bicyclesHtml);
        Assert.Contains("width=\"64\" height=\"64\"", bicyclesHtml);
        Assert.Contains("Chi tiết / In", bicyclesHtml);
        Assert.Contains("Tải mã QR", bicyclesHtml);
        Assert.Contains("Báo hỏng xe", bicyclesHtml);
        Assert.Contains("Tạm ngưng cho thuê", bicyclesHtml);
        Assert.Equal(4, System.Text.RegularExpressions.Regex.Matches(
            bicyclesHtml,
            "name=\"id\" value=\"(?:admin-active-bike|admin-inactive-bike)\"").Count);

        var detailsResponse = await admin.GetAsync("/Admin/BicycleDetails?id=admin-inactive-bike");
        var detailsHtml = WebUtility.HtmlDecode(await detailsResponse.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, detailsResponse.StatusCode);
        Assert.Contains("Không thể thuê: trạm ngừng hoạt động", detailsHtml);
        Assert.DoesNotContain("<span class=\"badge text-bg-success\" lang=\"vi\">Có thể thuê</span>", detailsHtml);

        var stationsResponse = await admin.GetAsync("/Admin/Stations");
        var stationsHtml = WebUtility.HtmlDecode(await stationsResponse.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, stationsResponse.StatusCode);
        Assert.Contains("admin-mobile-card-table admin-station-table", stationsHtml);
        Assert.Contains("data-label=\"Địa chỉ\"", stationsHtml);
        Assert.Contains("data-label=\"Sức chứa\"", stationsHtml);
        Assert.Contains("data-label=\"Số xe hiện có\"", stationsHtml);
        Assert.Contains("Xem mã trạm", stationsHtml);
        Assert.Contains("/Admin/DeactivateStation/http-station", stationsHtml);
        Assert.Contains("Sửa", stationsHtml);
        Assert.Contains("Xác nhận ngừng trạm", stationsHtml);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(
            stationsHtml,
            "action=\"/Admin/DeactivateStation/http-station\"").Cast<System.Text.RegularExpressions.Match>());
    }
}
