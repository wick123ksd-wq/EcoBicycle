using System.Net;
using System.Net.Http;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EcoBicycle.Tests.Integration;

public sealed class AdminPricingPolicyUiTests
{
    [Fact]
    public async Task AdminCanViewPoliciesAndCustomerIsForbidden()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();

        using var admin = CreateClient(factory, "admin");
        using var customer = CreateClient(factory, "customer-a");

        var response = await admin.GetAsync("/Admin/PricingPolicies");
        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Chính sách giá thuê", html);
        Assert.Contains("http-policy", html);
        Assert.Contains("10.000 VND", html);
        Assert.Contains("admin-mobile-card-table admin-pricing-table", html);
        Assert.Contains("data-label=\"Giá thuê mỗi giờ\"", html);
        Assert.Contains("data-label=\"Bắt đầu (UTC)\"", html);
        Assert.Contains("Xem mã chính sách", html);
        var tableStart = html.IndexOf("admin-pricing-table", StringComparison.Ordinal);
        var tableEnd = html.IndexOf("</table>", tableStart, StringComparison.OrdinalIgnoreCase);
        Assert.True(tableStart >= 0 && tableEnd > tableStart);
        var policyTable = html.Substring(tableStart, tableEnd - tableStart);
        Assert.DoesNotContain("<form", policyTable, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/Admin/PricingPolicies")).StatusCode);
    }

    [Fact]
    public async Task PolicyPageDisplaysEffectiveFutureAndExpiredStates()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();
        var now = DateTime.UtcNow;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            context.ChinhSachGiaThues.AddRange(
                new ChinhSachGiaThue { IdChinhSach = "policy-upcoming", DonGiaGio = 20000m, NgayBatDau = now.AddHours(1) },
                new ChinhSachGiaThue { IdChinhSach = "policy-expired", DonGiaGio = 30000m, NgayBatDau = now.AddDays(-2), NgayKetThuc = now.AddDays(-1) });
            await context.SaveChangesAsync();
        }

        using var admin = CreateClient(factory, "admin");
        var response = await admin.GetAsync("/Admin/PricingPolicies");
        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("http-policy", html);
        Assert.Contains("policy-upcoming", html);
        Assert.Contains("Chưa có hiệu lực", html);
        Assert.Contains("policy-expired", html);
        Assert.Contains("Đã hết hiệu lực", html);
    }

    [Fact]
    public async Task PolicyPageShowsEmptyStateWhenNoPoliciesExist()
    {
        using var factory = new BankTransferWebApplicationFactory();
        await factory.AssertSqliteProviderAsync();
        await factory.InitializeDatabaseAsync();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            context.KhoanNos.RemoveRange(context.KhoanNos);
            context.PhieuThues.RemoveRange(context.PhieuThues);
            context.ChinhSachGiaThues.RemoveRange(context.ChinhSachGiaThues);
            await context.SaveChangesAsync();
        }

        using var admin = CreateClient(factory, "admin");
        var response = await admin.GetAsync("/Admin/PricingPolicies");
        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Chưa có chính sách giá thuê nào.", html);
    }

    [Fact]
    public void PolicyStatusBoundariesAreInclusiveLikeDashboardQuery()
    {
        var now = DateTime.UtcNow;

        Assert.Equal("EFFECTIVE", AdminPricingPolicyListItemViewModel.ClassifyStatus(now, now, now));
        Assert.Equal("EFFECTIVE", AdminPricingPolicyListItemViewModel.ClassifyStatus(now.AddTicks(-1), now, now));
        Assert.Equal("UPCOMING", AdminPricingPolicyListItemViewModel.ClassifyStatus(now.AddTicks(1), null, now));
        Assert.Equal("EXPIRED", AdminPricingPolicyListItemViewModel.ClassifyStatus(now.AddTicks(-1), now.AddTicks(-1), now));
    }

    private static HttpClient CreateClient(BankTransferWebApplicationFactory factory, string identity)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, identity);
        return client;
    }
}
