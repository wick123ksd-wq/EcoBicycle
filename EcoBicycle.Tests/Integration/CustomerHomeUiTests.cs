using System.Net;
using System.IO;
using System.Text.RegularExpressions;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Presentation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace EcoBicycle.Tests.Integration;

public sealed class CustomerHomeUiTests
{
    private static readonly DateTime CustomerAActiveRentalStartUtc = new(2026, 11, 20, 8, 15, 0, DateTimeKind.Utc);

    [Fact]
    public async Task HomeRendersCustomerDashboardAndRoleAppropriateNavigation()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();

        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        customer.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-a");
        using var admin = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        admin.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "admin");
        using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var customerResponse = await customer.GetAsync("/Home/Index");
        var customerHtml = await customerResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, customerResponse.StatusCode);
        Assert.Contains("customer-mobile-dashboard", customerHtml);
        Assert.Contains("HTTP Test Station", customerHtml);
        Assert.Contains("Không có xe nào hiện có thể thuê tại các trạm đang hoạt động.", customerHtml);
        Assert.Contains("40,000 VND", customerHtml);
        Assert.Contains("3,000 VND", customerHtml);
        Assert.Contains("Mượn xe đạp", customerHtml);
        Assert.Contains("customer-action-card-primary", customerHtml);
        Assert.Contains("href=\"/Rental/Scan\"", customerHtml);
        Assert.DoesNotContain("Mua thẻ", customerHtml);
        Assert.DoesNotContain("Hoàn thẻ", customerHtml);
        Assert.Contains("Trạm xe", customerHtml);
        Assert.Contains("aria-current=\"page\"", customerHtml);
        Assert.DoesNotContain("Quản lý trạm xe", customerHtml);
        await SaveBrowserSnapshotAsync("customer-home", customerHtml);

        var stationResponse = await customer.GetAsync("/Station/Index");
        var stationHtml = await stationResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, stationResponse.StatusCode);
        Assert.Contains("station-mobile-cards", stationHtml);
        Assert.Contains("HTTP Test Station", stationHtml);
        await SaveBrowserSnapshotAsync("customer-stations", stationHtml);

        foreach (var route in new[] { "/Station/Details/http-station", "/Wallet", "/BankTransfer", "/Rental/Scan", "/Return" })
        {
            var response = await customer.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await SaveBrowserSnapshotAsync($"customer-{route.Trim('/').Replace('/', '-')}", await response.Content.ReadAsStringAsync());
        }

        var scannerHtml = await (await customer.GetAsync("/Rental/Scan")).Content.ReadAsStringAsync();
        Assert.Contains("Đang khởi động camera...", scannerHtml);
        Assert.DoesNotContain("id=\"start-scanner\"", scannerHtml);
        Assert.DoesNotContain("id=\"stop-scanner\"", scannerHtml);
        Assert.DoesNotContain("Bật camera", scannerHtml);
        Assert.DoesNotContain("Dừng camera", scannerHtml);
        Assert.Contains("id=\"retry-scanner\"", scannerHtml);
        Assert.Matches("<button\\b(?=[^>]*id=\"retry-scanner\")(?=[^>]*\\bhidden(?:\\s|>))[^>]*>", scannerHtml);
        Assert.Contains("rental-qr-scanner.js", scannerHtml);
        var tokenMatch = Regex.Match(scannerHtml, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"");
        Assert.True(tokenMatch.Success, "The rental scanner must render its anti-forgery token.");
        using (var previewForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(tokenMatch.Groups[1].Value),
            ["QrToken"] = "HTTP-A-QR"
        }))
        {
            var confirmResponse = await customer.PostAsync("/Rental/PreviewQr", previewForm);
            Assert.Equal(HttpStatusCode.OK, confirmResponse.StatusCode);
            var confirmationHtml = await confirmResponse.Content.ReadAsStringAsync();
            Assert.Contains("Xác nhận thuê xe", confirmationHtml);
            Assert.Contains("Xe bạn đã quét", confirmationHtml);
            Assert.DoesNotContain("Lượt thuê đang hoạt động.", confirmationHtml);
            await SaveBrowserSnapshotAsync("customer-rental-confirm", confirmationHtml);
        }

        var adminResponse = await admin.GetAsync("/Home/Index");
        var adminHtml = await adminResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, adminResponse.StatusCode);
        Assert.DoesNotContain("mobile-customer-navigation", adminHtml);
        Assert.DoesNotContain("customer-mobile-dashboard", adminHtml);
        Assert.Contains("Bảng điều khiển", adminHtml);
        Assert.Contains("Quản lý trạm xe", adminHtml);
        Assert.DoesNotContain("Mượn xe</span>", adminHtml);
        await SaveBrowserSnapshotAsync("admin-home", adminHtml);

        foreach (var route in new[] { "/AdminTopUp", "/Admin/Stations" })
        {
            var response = await admin.GetAsync(route);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await SaveBrowserSnapshotAsync($"admin-{route.Trim('/').Replace('/', '-')}", await response.Content.ReadAsStringAsync());
        }

        var anonymousResponse = await anonymous.GetAsync("/Home/Index");
        var anonymousHtml = await anonymousResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, anonymousResponse.StatusCode);
        Assert.DoesNotContain("mobile-customer-navigation", anonymousHtml);
        Assert.DoesNotContain("customer-mobile-dashboard", anonymousHtml);
        Assert.Contains("Đăng nhập", anonymousHtml);
        Assert.Contains("Đăng ký", anonymousHtml);
        Assert.DoesNotContain("Quản lý trạm xe", anonymousHtml);
    }

    [Fact]
    public async Task WalletRendersFinancialHistoryAsSeparateResponsiveCards()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();

        var now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            context.GiaoDichVis.AddRange(
                new GiaoDichVi
                {
                    IdGiaoDich = "wallet-ui-topup-ledger", IdVi = "http-wallet-a", SoTien = 15000m,
                    LoaiGiaoDich = "TOPUP", TrangThai = "COMPLETED", ThoiGianTao = now.AddMinutes(-5)
                },
                new GiaoDichVi
                {
                    IdGiaoDich = "wallet-ui-return-ledger", IdVi = "http-wallet-a", IdPhieuThue = "http-rental-a",
                    SoTien = -10000m, LoaiGiaoDich = "RETURN", TrangThai = "COMPLETED", ThoiGianTao = now.AddMinutes(-4)
                },
                new GiaoDichVi
                {
                    IdGiaoDich = "wallet-ui-debt-ledger", IdVi = "http-wallet-a", IdPhieuThue = "http-rental-a",
                    SoTien = -2000m, LoaiGiaoDich = "DEBT_PAYMENT", TrangThai = "COMPLETED", ThoiGianTao = now.AddMinutes(-3)
                },
                new GiaoDichVi
                {
                    IdGiaoDich = "wallet-ui-simulated-ledger", IdVi = "http-wallet-a", SoTien = 1000m,
                    LoaiGiaoDich = "TEST_CREDIT", TrangThai = "SIMULATED", ThoiGianTao = now.AddMinutes(-2)
                });
            context.ThanhToanNos.Add(new ThanhToanNo
            {
                IdThanhToanNo = "wallet-ui-repayment", IdKhoanNo = "http-debt-a", IdGiaoDich = "wallet-ui-debt-ledger",
                SoTien = 2000m, ThoiGianThanhToan = now.AddMinutes(-3)
            });
            context.YeuCauNapTiens.AddRange(
                new YeuCauNapTien
                {
                    IdYeuCauNapTien = "wallet-ui-approved-request", IdTaiKhoan = BankTransferWebApplicationFactory.CustomerAId,
                    SoTien = 15000m, MaChuyenKhoan = "ECO-WALLET-APPROVED", MaGiaoDichKhachHang = "CUSTOMER-REFERENCE",
                    MaGiaoDichXacNhan = "ADMIN-VERIFIED-REFERENCE", TrangThai = "APPROVED", NgayTao = now.AddMinutes(-5),
                    IdGiaoDichVi = "wallet-ui-topup-ledger"
                },
                new YeuCauNapTien
                {
                    IdYeuCauNapTien = "wallet-ui-rejected-request", IdTaiKhoan = BankTransferWebApplicationFactory.CustomerAId,
                    SoTien = 8000m, MaChuyenKhoan = "ECO-WALLET-REJECTED", TrangThai = "REJECTED", NgayTao = now.AddMinutes(-1)
                });
            await context.SaveChangesAsync();
        }

        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        customer.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-a");
        var response = await customer.GetAsync("/Wallet");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("40,000", html);
        Assert.Contains("3,000 VND", html);
        Assert.Contains("Lần cập nhật hồ sơ ví", html);
        Assert.Contains("có thể không trùng với giao dịch gần nhất", html);
        Assert.Contains("href=\"/BankTransfer\"", html);
        Assert.Contains("Nạp tiền ngay", html);
        Assert.Contains("Lịch sử giao dịch ví", html);
        Assert.Contains("−10,000", html);
        Assert.Contains("+15,000", html);
        Assert.Contains("Công nợ và thanh toán", html);
        Assert.Contains("Khoản nợ ban đầu", html);
        Assert.Contains("Lịch sử thanh toán nợ", html);
        Assert.Contains("−2,000", html);
        Assert.Contains("Yêu cầu nạp tiền qua ngân hàng", html);
        Assert.Contains("Đã duyệt", html);
        Assert.Contains("Từ chối", html);
        Assert.Contains("ECO-WALLET-APPROVED", html);
        Assert.Contains("CUSTOMER-REFERENCE", html);
        Assert.Contains("Mã giao dịch khách hàng cung cấp", html);
        Assert.DoesNotContain("ADMIN-VERIFIED-REFERENCE", html);
        Assert.Contains("Giao dịch mô phỏng", html);
        Assert.Contains("chưa tính vào số dư ví", html);
        Assert.DoesNotContain("<table", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("<details", html);
        Assert.Contains("class=\"wallet-record-card\"", html);
    }

    [Fact]
    public async Task HomeShowsOnlyAuthenticatedCustomersOwnActiveRentalAndFriendlyEmptyState()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            var rental = await context.PhieuThues.SingleAsync(item => item.IdPhieuThue == "http-rental-a");
            rental.TrangThai = "ACTIVE";
            rental.ThoiGianBatDau = CustomerAActiveRentalStartUtc;
            await context.SaveChangesAsync();
        }

        using var customerA = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        customerA.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-a");
        using var customerB = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        customerB.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-b");
        using var admin = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        admin.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "admin");
        using var anonymous = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var customerAResponse = await customerA.GetAsync("/Home/Index");
        var customerAHtml = await customerAResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, customerAResponse.StatusCode);
        Assert.Contains("Lượt thuê hiện tại", customerAHtml);
        Assert.Contains("HTTP Bike A", customerAHtml);
        Assert.Contains(DisplayFormatting.VietnamDateTime(CustomerAActiveRentalStartUtc), customerAHtml);
        Assert.Contains("10,000 VND/giờ", customerAHtml);
        Assert.Contains("Đang thuê", WebUtility.HtmlDecode(customerAHtml));
        Assert.Contains("href=\"/Return\"", customerAHtml);
        Assert.Contains("40,000 VND", customerAHtml);
        Assert.Contains("3,000 VND", customerAHtml);
        Assert.Contains("HTTP Test Station", customerAHtml);

        var customerBResponse = await customerB.GetAsync("/Home/Index");
        var customerBHtml = await customerBResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, customerBResponse.StatusCode);
        Assert.Contains("Bạn hiện không có lượt thuê xe nào đang hoạt động.", customerBHtml);
        Assert.DoesNotContain("HTTP Bike A", customerBHtml);
        Assert.DoesNotContain("10,000 VND/giờ", customerBHtml);
        Assert.Contains("href=\"/Rental/Scan\"", customerBHtml);

        foreach (var client in new[] { admin, anonymous })
        {
            var response = await client.GetAsync("/Home/Index");
            var html = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("Lượt thuê hiện tại", html);
            Assert.DoesNotContain("HTTP Bike A", html);
            Assert.DoesNotContain("40,000 VND", html);
            Assert.DoesNotContain("3,000 VND", html);
        }
    }

    [Fact]
    public async Task StationDetailsHidesBicycleIdsAndShowsOneSharedQrScannerAction()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();

        using var customer = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        customer.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-a");

        var response = await customer.GetAsync("/Station/Details/http-station");
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("HTTP Test Station", html);
        Assert.DoesNotContain("http-bike-a", html);
        Assert.DoesNotContain("http-bike-b", html);
        Assert.Collection(Regex.Matches(html, "Xem chi tiết").Cast<Match>(), _ => { }, _ => { });
        Assert.Collection(Regex.Matches(html, "<details\\b").Cast<Match>(), _ => { }, _ => { });
        Assert.DoesNotContain("Quét mã QR để thuê</a>", html);
        Assert.Single(Regex.Matches(html, "id=\"station-shared-qr-scan\"").Cast<Match>());
        Assert.Matches("<a\\b(?=[^>]*id=\"station-shared-qr-scan\")(?=[^>]*href=\"/Rental/Scan\")[^>]*>", html);
        Assert.DoesNotContain("station-bike-id", html);
    }

    private static async Task SaveBrowserSnapshotAsync(string name, string html)
    {
        if (Environment.GetEnvironmentVariable("ECOBICYCLE_UI_BROWSER_SNAPSHOT") != "1")
            return;

        var outputDirectory = Path.Combine(AppContext.BaseDirectory, "browser-snapshots");
        Directory.CreateDirectory(outputDirectory);
        var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
        var bootstrapUrl = new Uri(Path.Combine(projectRoot, "EcoBicycle", "wwwroot", "lib", "bootstrap", "dist", "css", "bootstrap.min.css")).AbsoluteUri;
        var siteCssUrl = new Uri(Path.Combine(projectRoot, "EcoBicycle", "wwwroot", "css", "site.css")).AbsoluteUri;
        var scopedCssUrl = new Uri(Path.Combine(projectRoot, "EcoBicycle", "obj", "Audit", "net10.0", "scopedcss", "bundle", "EcoBicycle.styles.css")).AbsoluteUri;
        html = html.Replace("href=\"/lib/bootstrap/dist/css/bootstrap.min.css", $"href=\"{bootstrapUrl}", StringComparison.Ordinal)
                   .Replace("href=\"/css/site.css", $"href=\"{siteCssUrl}", StringComparison.Ordinal)
                   .Replace("href=\"/EcoBicycle.styles.css", $"href=\"{scopedCssUrl}", StringComparison.Ordinal);
        await File.WriteAllTextAsync(Path.Combine(outputDirectory, $"{name}.html"), html);
    }
}
