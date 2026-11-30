using System.Security.Claims;
using EcoBicycle.Controllers;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EcoBicycle.Tests.Controllers;

public sealed class WalletControllerTests
{
    private static readonly DateTime Now = new(2026, 1, 10, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Index_RequiresCustomerRoleAndClaimIdentity()
    {
        using var context = TestContextFactory.CreateContext();
        var controller = CreateController(context, null);

        var result = await controller.Index();

        Assert.IsType<ForbidResult>(result);
        Assert.Contains(typeof(WalletController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>(), attribute => attribute.Roles == "CUSTOMER");
        Assert.DoesNotContain(typeof(WalletController).GetMethod(nameof(WalletController.Index))!.GetParameters(),
            parameter => parameter.Name!.Contains("account", StringComparison.OrdinalIgnoreCase));
        Assert.Null(typeof(WalletHistoryIndexViewModel).GetProperty("AccountId"));
    }

    [Fact]
    public async Task Index_UsesClaimScopedStoredBalanceAndPositiveOutstandingDebtOnly()
    {
        using var context = TestContextFactory.CreateContext();
        await SeedBaseAsync(context, "customer-a", "customer-b");
        context.ViDienTus.Single(wallet => wallet.IdTaiKhoan == "customer-a").SoDuKhaDung = 12345m;
        context.GiaoDichVis.Add(Transaction("ledger-negative", "wallet-customer-a", -50000m, "RETURN", Now));
        context.GiaoDichVis.Add(Transaction("ledger-foreign", "wallet-customer-b", 500000m, "TOPUP", Now));
        context.GiaoDichVis.Add(Transaction("ledger-foreign-debt-payment", "wallet-customer-b", -10000m, "DEBT_PAYMENT", Now));
        AddDebt(context, "debt-a-unpaid", "customer-a", "rental-a-unpaid", 100000m, 40000m, "UNPAID", Now);
        AddDebt(context, "debt-a-paid", "customer-a", "rental-a-paid", 50000m, 0m, "PAID", Now);
        AddDebt(context, "debt-b", "customer-b", "rental-b", 900000m, 900000m, "UNPAID", Now);
        context.ThanhToanNos.Add(Repayment("foreign-repayment", "debt-b", "ledger-foreign-debt-payment", Now));
        context.YeuCauNapTiens.Add(Request("foreign-request", "customer-b", Now));
        await context.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(context, "customer-a").Index());
        var model = Assert.IsType<WalletHistoryIndexViewModel>(result.Model);

        Assert.Equal(12345m, model.WalletBalance);
        Assert.Equal(40000m, model.OutstandingDebt);
        Assert.Equal(new[] { "debt-a-unpaid", "debt-a-paid" }, model.Debts.Items.Select(debt => debt.DebtId));
        Assert.Equal(-50000m, Assert.Single(model.Transactions.Items).Amount);
        Assert.Empty(model.Repayments.Items);
        Assert.Empty(model.TopUpRequests.Items);
    }

    [Fact]
    public async Task Index_ReturnBreakdownUsesOriginalDebtAndShowsRepaymentOnlyOnce()
    {
        using var context = TestContextFactory.CreateContext();
        await SeedBaseAsync(context, "customer-a");
        var rental = AddRental(context, "rental-return", "customer-a");
        AddDebt(context, "debt-return", "customer-a", "rental-return", 70000m, 40000m, "UNPAID", Now);
        var returnLedger = Transaction("return-ledger", "wallet-customer-a", -100000m, "RETURN", Now, rental.IdPhieuThue);
        returnLedger.PhieuThue = rental;
        var repaymentLedger = Transaction("debt-payment-ledger", "wallet-customer-a", -30000m, "DEBT_PAYMENT", Now.AddMinutes(1), rental.IdPhieuThue);
        repaymentLedger.PhieuThue = rental;
        context.GiaoDichVis.AddRange(returnLedger, repaymentLedger);
        context.ThanhToanNos.Add(new ThanhToanNo
        {
            IdThanhToanNo = "repayment-one", IdKhoanNo = "debt-return", IdGiaoDich = "debt-payment-ledger",
            SoTien = 30000m, ThoiGianThanhToan = Now.AddMinutes(1)
        });
        await context.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(context, "customer-a").Index());
        var model = Assert.IsType<WalletHistoryIndexViewModel>(result.Model);
        var returnItem = Assert.Single(model.Transactions.Items);
        var repayment = Assert.Single(model.Repayments.Items);
        var debt = Assert.Single(model.Debts.Items);

        Assert.Equal("RETURN", returnItem.Type);
        Assert.Equal(100000m, returnItem.ReturnFee);
        Assert.Equal(30000m, returnItem.WalletPaidForReturn);
        Assert.Equal(70000m, returnItem.DebtCreatedForReturn);
        Assert.True(returnItem.ReturnBreakdownAvailable);
        Assert.Equal("Test bicycle", returnItem.BicycleName);
        Assert.Equal(30000m, repayment.Amount);
        Assert.Equal("debt-return", repayment.DebtId);
        Assert.DoesNotContain(model.Transactions.Items, item => item.Type == "DEBT_PAYMENT");
        Assert.Equal(70000m, debt.OriginalAmount);
        Assert.Equal(30000m, debt.AmountPaid);
        Assert.Equal(40000m, debt.RemainingAmount);
    }

    [Fact]
    public async Task Index_HidesRentalAndBicycleWhenDebtRentalOwnershipIsInconsistent()
    {
        using var context = TestContextFactory.CreateContext();
        await SeedBaseAsync(context, "customer-a", "customer-b");
        AddDebt(context, "customer-debt-foreign-rental", "customer-a", "foreign-rental", 50000m, 50000m, "UNPAID", Now);
        context.PhieuThues.Local.Single(rental => rental.IdPhieuThue == "foreign-rental").IdTaiKhoan = "customer-b";
        context.GiaoDichVis.Add(Transaction("customer-return-foreign-link", "wallet-customer-a", -100000m, "RETURN", Now, "foreign-rental"));
        await context.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(context, "customer-a").Index());
        var model = Assert.IsType<WalletHistoryIndexViewModel>(result.Model);
        var debt = Assert.Single(model.Debts.Items);
        var transaction = Assert.Single(model.Transactions.Items);

        Assert.Null(debt.RelatedRentalId);
        Assert.Null(debt.BicycleName);
        Assert.Null(transaction.RelatedRentalId);
        Assert.Null(transaction.BicycleName);
        Assert.False(transaction.ReturnBreakdownAvailable);
        Assert.Null(transaction.DebtCreatedForReturn);
    }

    [Fact]
    public async Task Index_ShowsTopUpRequestSeparatelyFromItsLinkedWalletCredit()
    {
        using var context = TestContextFactory.CreateContext();
        await SeedBaseAsync(context, "customer-a");
        context.GiaoDichVis.Add(Transaction("approved-topup-ledger", "wallet-customer-a", 50000m, "TOPUP", Now));
        context.YeuCauNapTiens.AddRange(
            new YeuCauNapTien
            {
                IdYeuCauNapTien = "approved-request", IdTaiKhoan = "customer-a", SoTien = 50000m,
                MaChuyenKhoan = "ECO-APPROVED", TrangThai = "APPROVED", NgayTao = Now,
                IdGiaoDichVi = "approved-topup-ledger", MaGiaoDichKhachHang = "BANK-REF"
            },
            new YeuCauNapTien
            {
                IdYeuCauNapTien = "pending-request", IdTaiKhoan = "customer-a", SoTien = 25000m,
                MaChuyenKhoan = "ECO-PENDING", TrangThai = "PENDING", NgayTao = Now.AddMinutes(1)
            });
        await context.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(context, "customer-a").Index());
        var model = Assert.IsType<WalletHistoryIndexViewModel>(result.Model);

        var transaction = Assert.Single(model.Transactions.Items);
        Assert.Equal("ECO-APPROVED", transaction.TopUpReference);
        Assert.Equal(2, model.TopUpRequests.TotalItems);
        Assert.Contains(model.TopUpRequests.Items, item => item.Status == "PENDING" && item.Amount == 25000m);
        Assert.Contains(model.TopUpRequests.Items, item => item.Status == "APPROVED" && item.Amount == 50000m);
    }

    [Fact]
    public async Task Index_OrdersEqualTimestampsByStableIdsForEachSection()
    {
        using var context = TestContextFactory.CreateContext();
        await SeedBaseAsync(context, "customer-a");
        AddDebt(context, "debt-a", "customer-a", "rental-a", 100m, 100m, "UNPAID", Now);
        AddDebt(context, "debt-z", "customer-a", "rental-z", 100m, 100m, "UNPAID", Now);
        context.GiaoDichVis.AddRange(
            Transaction("ledger-a", "wallet-customer-a", 10m, "TOPUP", Now),
            Transaction("ledger-z", "wallet-customer-a", 10m, "TOPUP", Now),
            Transaction("pay-ledger-a", "wallet-customer-a", -10m, "DEBT_PAYMENT", Now),
            Transaction("pay-ledger-z", "wallet-customer-a", -10m, "DEBT_PAYMENT", Now));
        context.ThanhToanNos.AddRange(
            Repayment("repayment-a", "debt-a", "pay-ledger-a", Now),
            Repayment("repayment-z", "debt-z", "pay-ledger-z", Now));
        context.YeuCauNapTiens.AddRange(
            Request("request-a", "customer-a", Now),
            Request("request-z", "customer-a", Now));
        await context.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(context, "customer-a").Index());
        var model = Assert.IsType<WalletHistoryIndexViewModel>(result.Model);

        Assert.Equal(new[] { "ledger-z", "ledger-a" }, model.Transactions.Items.Select(item => item.TransactionId));
        Assert.Equal(new[] { "debt-z", "debt-a" }, model.Debts.Items.Select(item => item.DebtId));
        Assert.Equal(new[] { "repayment-z", "repayment-a" }, model.Repayments.Items.Select(item => item.RepaymentId));
        Assert.Equal(new[] { "request-z", "request-a" }, model.TopUpRequests.Items.Select(item => item.RequestId));
    }

    [Fact]
    public async Task Index_UsesIndependentPagesAndClampsInvalidAndOutOfRangeValues()
    {
        using var context = TestContextFactory.CreateContext();
        await SeedBaseAsync(context, "customer-a");
        for (var i = 1; i <= 21; i++)
        {
            context.GiaoDichVis.Add(Transaction($"ledger-{i:D2}", "wallet-customer-a", 1m, "TOPUP", Now.AddMinutes(i)));
            context.GiaoDichVis.Add(Transaction($"repayment-ledger-{i:D2}", "wallet-customer-a", -1m, "DEBT_PAYMENT", Now.AddMinutes(i)));
            AddDebt(context, $"debt-{i:D2}", "customer-a", $"rental-{i:D2}", 10m, 10m, "UNPAID", Now.AddMinutes(i));
            context.ThanhToanNos.Add(Repayment($"repayment-{i:D2}", $"debt-{i:D2}", $"repayment-ledger-{i:D2}", Now.AddMinutes(i)));
            context.YeuCauNapTiens.Add(Request($"request-{i:D2}", "customer-a", Now.AddMinutes(i)));
        }
        await context.SaveChangesAsync();

        var result = Assert.IsType<ViewResult>(await CreateController(context, "customer-a").Index(
            transactionPage: -2, debtPage: 2, repaymentPage: 0, requestPage: int.MaxValue));
        var model = Assert.IsType<WalletHistoryIndexViewModel>(result.Model);

        Assert.Equal(1, model.Transactions.PageNumber);
        Assert.Equal(21, model.Debts.TotalItems);
        Assert.Equal(2, model.Debts.PageNumber);
        Assert.Equal(1, model.Repayments.PageNumber);
        Assert.Equal(2, model.TopUpRequests.PageNumber);
        Assert.Equal(20, model.Transactions.Items.Count);
        Assert.Single(model.Debts.Items);
        Assert.Equal(20, model.Repayments.Items.Count);
        Assert.Single(model.TopUpRequests.Items);
    }

    [Fact]
    public async Task Index_ReturnsNotFoundWhenClaimedCustomerHasNoWallet()
    {
        using var context = TestContextFactory.CreateContext();
        context.TaiKhoans.Add(Account("customer-a"));
        await context.SaveChangesAsync();

        var result = await CreateController(context, "customer-a").Index();

        Assert.IsType<NotFoundResult>(result);
    }

    private static WalletController CreateController(EcoBicycleContext context, string? customerId)
    {
        var claims = new List<Claim>();
        if (customerId != null)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, customerId));
            claims.Add(new Claim(ClaimTypes.Role, "CUSTOMER"));
        }

        return new WalletController(context)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(claims, customerId == null ? null : "test"))
                }
            }
        };
    }

    private static async Task SeedBaseAsync(EcoBicycleContext context, params string[] customerIds)
    {
        context.TramXes.Add(new TramXe
        {
            IdTram = "station", TenTram = "Test station", DiaChi = "Test address", SucChua = 10, TrangThai = "ACTIVE"
        });
        context.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "policy", DonGiaGio = 10000m, NgayBatDau = Now.AddDays(-1) });
        context.XeDaps.Add(new XeDap { IdXe = "bike", IdTram = "station", MaQr = "QR-WALLET-TEST", TenXe = "Test bicycle", TrangThai = "AVAILABLE" });
        foreach (var customerId in customerIds)
        {
            context.TaiKhoans.Add(Account(customerId));
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = $"wallet-{customerId}", IdTaiKhoan = customerId, SoDuKhaDung = 50000m, NgayCapNhat = Now
            });
        }
        await context.SaveChangesAsync();
    }

    private static TaiKhoan Account(string id) => new()
    {
        IdTaiKhoan = id, HoTen = id, Email = $"{id}@example.test", MatKhauMaHoa = "hash",
        VaiTro = "CUSTOMER", TrangThai = "ACTIVE", NgayTao = Now
    };

    private static PhieuThue AddRental(EcoBicycleContext context, string rentalId, string customerId)
    {
        var existingRental = context.PhieuThues.Local.SingleOrDefault(rental => rental.IdPhieuThue == rentalId);
        if (existingRental != null)
        {
            if (existingRental.IdTaiKhoan != customerId)
                throw new InvalidOperationException("A tracked rental with this ID belongs to a different customer.");

            return existingRental;
        }

        var newRental = new PhieuThue
        {
            IdPhieuThue = rentalId, IdTaiKhoan = customerId, IdXe = "bike", IdChinhSach = "policy", IdTramNhan = "station",
            ThoiGianBatDau = Now.AddHours(-1), DonGiaApDung = 10000m, TrangThai = "COMPLETED"
        };
        context.PhieuThues.Add(newRental);
        return newRental;
    }

    private static void AddDebt(EcoBicycleContext context, string debtId, string customerId, string rentalId,
        decimal original, decimal remaining, string status, DateTime createdAt)
    {
        var rental = AddRental(context, rentalId, customerId);
        context.KhoanNos.Add(new KhoanNo
        {
            IdKhoanNo = debtId, IdTaiKhoan = customerId, IdPhieuThue = rentalId,
            SoTienBanDau = original, SoTienConLai = remaining, TrangThai = status, NgayTao = createdAt,
            PhieuThue = rental
        });
    }

    private static GiaoDichVi Transaction(string id, string walletId, decimal amount, string type,
        DateTime createdAt, string? rentalId = null) => new()
    {
        IdGiaoDich = id, IdVi = walletId, IdPhieuThue = rentalId, SoTien = amount,
        LoaiGiaoDich = type, TrangThai = "COMPLETED", ThoiGianTao = createdAt
    };

    private static ThanhToanNo Repayment(string id, string debtId, string transactionId, DateTime paidAt) => new()
    {
        IdThanhToanNo = id, IdKhoanNo = debtId, IdGiaoDich = transactionId, SoTien = 10m, ThoiGianThanhToan = paidAt
    };

    private static YeuCauNapTien Request(string id, string customerId, DateTime createdAt) => new()
    {
        IdYeuCauNapTien = id, IdTaiKhoan = customerId, SoTien = 10000m,
        MaChuyenKhoan = $"ECO-{id}", TrangThai = "PENDING", NgayTao = createdAt
    };
}
