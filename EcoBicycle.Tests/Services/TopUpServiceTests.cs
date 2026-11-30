using System;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public class TopUpServiceTests
    {
        private EcoBicycleContext GetContext()
        {
            var ctx = TestContextFactory.CreateContext();

            // Seed reference data
            if (!ctx.TramXes.Any())
                ctx.TramXes.Add(new TramXe { IdTram = "station1", TenTram = "Main", DiaChi = "Addr", TrangThai = "ACTIVE" });
            if (!ctx.ChinhSachGiaThues.Any())
                ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "policy1", DonGiaGio = 50000m, NgayBatDau = DateTime.UtcNow.AddDays(-30) });
                // Seed a bike for potential rental references
                ctx.XeDaps.Add(new XeDap { IdXe = "bike1", IdTram = "station1", MaQr = "QR-TEST-TOPUP-001", TrangThai = "AVAILABLE", TenXe = "Bike 1" });

            ctx.SaveChanges();
            return ctx;
        }

        private TaiKhoan CreateAccountWithWallet(string accountId, decimal balance, EcoBicycleContext ctx)
        {
            var account = new TaiKhoan
            {
                IdTaiKhoan = accountId,
                HoTen = "User",
                Email = "user@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet" + accountId, IdTaiKhoan = accountId, SoDuKhaDung = balance, NgayCapNhat = DateTime.UtcNow };
            account.ViDienTu = wallet;
            ctx.TaiKhoans.Add(account);
            ctx.ViDienTus.Add(wallet);
            return account;
        }

        [Fact]
        public async Task TopUp_NoOutstandingDebt_CreditsFullAmount()
        {
            using var ctx = GetContext();
            var acc = CreateAccountWithWallet("acc1", 50000m, ctx);
            ctx.SaveChanges();

            var service = new TopUpService(ctx);
            var wallet = await service.TopUpAsync(acc.IdTaiKhoan, 30000m);

            Assert.Equal(80000m, wallet.SoDuKhaDung);
            Assert.Empty(ctx.KhoanNos);
            var tx = await ctx.GiaoDichVis.FirstAsync();
            Assert.Equal(30000m, tx.SoTien);
        }

        [Fact]
        public async Task TopUp_WithOutstandingDebt_RepaysDebtFirst()
        {
            using var ctx = GetContext();
            var acc = CreateAccountWithWallet("acc2", 10000m, ctx);
            // Create two separate rentals for each debt to satisfy one‑to‑one constraint
            var rental1 = new PhieuThue
            {
                IdPhieuThue = "rental1",
                IdTaiKhoan = acc.IdTaiKhoan,
                IdXe = "bike1",
                IdChinhSach = "policy1",
                IdTramNhan = "station1",
                NgayThue = DateTime.UtcNow.AddDays(-1),
                TrangThai = "PAID",
                ThoiGianBatDau = DateTime.UtcNow.AddHours(-2)
            };
            var rental2 = new PhieuThue
            {
                IdPhieuThue = "rental2",
                IdTaiKhoan = acc.IdTaiKhoan,
                IdXe = "bike1",
                IdChinhSach = "policy1",
                IdTramNhan = "station1",
                NgayThue = DateTime.UtcNow.AddDays(-1),
                TrangThai = "PAID",
                ThoiGianBatDau = DateTime.UtcNow.AddHours(-2)
            };
            ctx.PhieuThues.AddRange(rental1, rental2);
            // Two debts FIFO, each linked to its own rental
            ctx.KhoanNos.Add(new KhoanNo { IdKhoanNo = "debt1", IdTaiKhoan = acc.IdTaiKhoan, IdPhieuThue = rental1.IdPhieuThue, SoTienBanDau = 30000m, SoTienConLai = 30000m, TrangThai = "UNPAID", NgayTao = DateTime.UtcNow.AddHours(-3) });
            ctx.KhoanNos.Add(new KhoanNo { IdKhoanNo = "debt2", IdTaiKhoan = acc.IdTaiKhoan, IdPhieuThue = rental2.IdPhieuThue, SoTienBanDau = 20000m, SoTienConLai = 20000m, TrangThai = "UNPAID", NgayTao = DateTime.UtcNow.AddHours(-2) });
            ctx.SaveChanges();

            var service = new TopUpService(ctx);
            var wallet = await service.TopUpAsync(acc.IdTaiKhoan, 40000m);

            // Debt1 fully repaid (30k), debt2 partially repaid (10k out of 20k)
// Note: because each debt is linked to a distinct rental, both repayments are processed.
            var debt1 = await ctx.KhoanNos.FirstAsync(d => d.IdKhoanNo == "debt1");
            var debt2 = await ctx.KhoanNos.FirstAsync(d => d.IdKhoanNo == "debt2");
            Assert.Equal(0m, debt1.SoTienConLai);
            Assert.Equal("PAID", debt1.TrangThai);
            Assert.Equal(10000m, debt2.SoTienConLai);
            Assert.Equal("UNPAID", debt2.TrangThai);
            // Wallet should have original 10k + remaining 10k after debt repayment
            Assert.Equal(10000m, wallet.SoDuKhaDung);
            // TOPUP transaction should record the full incoming amount (40k)
            var topupTx = await ctx.GiaoDichVis.FirstAsync(t => t.LoaiGiaoDich == "TOPUP");
            Assert.Equal(40000m, topupTx.SoTien);
            // Verify DEBT_PAYMENT transactions for each repayment
            var debtPayments = await ctx.GiaoDichVis.Where(t => t.LoaiGiaoDich == "DEBT_PAYMENT").ToListAsync();
            Assert.Equal(2, debtPayments.Count);
        }

        [Fact]
        public async Task TopUp_WithDebtTimestampsTied_UsesDebtIdAsStableFifoTieBreaker()
        {
            using var ctx = GetContext();
            var account = CreateAccountWithWallet("tie-account", 0m, ctx);
            var timestamp = DateTime.UtcNow.AddHours(-1);
            var firstRental = new PhieuThue
            {
                IdPhieuThue = "tie-rental-a", IdTaiKhoan = account.IdTaiKhoan, IdXe = "bike1",
                IdChinhSach = "policy1", IdTramNhan = "station1", ThoiGianBatDau = timestamp, TrangThai = "COMPLETED"
            };
            var secondRental = new PhieuThue
            {
                IdPhieuThue = "tie-rental-z", IdTaiKhoan = account.IdTaiKhoan, IdXe = "bike1",
                IdChinhSach = "policy1", IdTramNhan = "station1", ThoiGianBatDau = timestamp, TrangThai = "COMPLETED"
            };
            ctx.PhieuThues.AddRange(firstRental, secondRental);
            ctx.KhoanNos.AddRange(
                new KhoanNo { IdKhoanNo = "tie-debt-z", IdTaiKhoan = account.IdTaiKhoan, IdPhieuThue = secondRental.IdPhieuThue, SoTienBanDau = 20000m, SoTienConLai = 20000m, TrangThai = "UNPAID", NgayTao = timestamp },
                new KhoanNo { IdKhoanNo = "tie-debt-a", IdTaiKhoan = account.IdTaiKhoan, IdPhieuThue = firstRental.IdPhieuThue, SoTienBanDau = 20000m, SoTienConLai = 20000m, TrangThai = "UNPAID", NgayTao = timestamp });
            await ctx.SaveChangesAsync();

            await new TopUpService(ctx).TopUpAsync(account.IdTaiKhoan, 25000m);

            Assert.Equal(0m, (await ctx.KhoanNos.SingleAsync(d => d.IdKhoanNo == "tie-debt-a")).SoTienConLai);
            Assert.Equal(15000m, (await ctx.KhoanNos.SingleAsync(d => d.IdKhoanNo == "tie-debt-z")).SoTienConLai);
        }

        [Fact]
        public async Task SimulatedCredit_UpdatesWalletAndUsesTestTransactionMarker()
        {
            using var ctx = GetContext();
            var account = CreateAccountWithWallet("sim1", 0m, ctx);
            ctx.SaveChanges();
            var guard = new Mock<IDevelopmentTopUpAccessGuard>();
            guard.Setup(g => g.IsAllowed()).Returns(true);

            var service = new DevelopmentTopUpService(ctx, guard.Object);
            var wallet = await service.SimulateTopUpAsync(account.IdTaiKhoan, 50000m);

            Assert.Equal(50000m, wallet.SoDuKhaDung);
            var transaction = await ctx.GiaoDichVis.SingleAsync();
            Assert.Equal("TEST_CREDIT", transaction.LoaiGiaoDich);
            Assert.Equal("SIMULATED", transaction.TrangThai);
            Assert.False(transaction.LoaiGiaoDich == "TOPUP" && transaction.TrangThai == "COMPLETED");
        }

        [Fact]
        public async Task SimulatedCredit_RepaysDebtFifoAndMarksLedgerEntriesSimulated()
        {
            using var ctx = GetContext();
            var account = CreateAccountWithWallet("sim2", 10000m, ctx);
            var now = DateTime.UtcNow;
            var firstRental = new PhieuThue
            {
                IdPhieuThue = "simRental1", IdTaiKhoan = account.IdTaiKhoan, IdXe = "bike1",
                IdChinhSach = "policy1", IdTramNhan = "station1", ThoiGianBatDau = now.AddDays(-2), TrangThai = "COMPLETED"
            };
            var secondRental = new PhieuThue
            {
                IdPhieuThue = "simRental2", IdTaiKhoan = account.IdTaiKhoan, IdXe = "bike1",
                IdChinhSach = "policy1", IdTramNhan = "station1", ThoiGianBatDau = now.AddDays(-1), TrangThai = "COMPLETED"
            };
            ctx.PhieuThues.AddRange(firstRental, secondRental);
            ctx.KhoanNos.AddRange(
                new KhoanNo { IdKhoanNo = "simDebt1", IdTaiKhoan = account.IdTaiKhoan, IdPhieuThue = firstRental.IdPhieuThue, SoTienBanDau = 30000m, SoTienConLai = 30000m, TrangThai = "UNPAID", NgayTao = now.AddHours(-3) },
                new KhoanNo { IdKhoanNo = "simDebt2", IdTaiKhoan = account.IdTaiKhoan, IdPhieuThue = secondRental.IdPhieuThue, SoTienBanDau = 20000m, SoTienConLai = 20000m, TrangThai = "UNPAID", NgayTao = now.AddHours(-2) });
            ctx.SaveChanges();
            var guard = new Mock<IDevelopmentTopUpAccessGuard>();
            guard.Setup(g => g.IsAllowed()).Returns(true);

            var service = new DevelopmentTopUpService(ctx, guard.Object);
            var wallet = await service.SimulateTopUpAsync(account.IdTaiKhoan, 40000m);

            Assert.Equal(10000m, wallet.SoDuKhaDung);
            Assert.Equal(0m, (await ctx.KhoanNos.SingleAsync(d => d.IdKhoanNo == "simDebt1")).SoTienConLai);
            Assert.Equal(10000m, (await ctx.KhoanNos.SingleAsync(d => d.IdKhoanNo == "simDebt2")).SoTienConLai);
            var transactions = await ctx.GiaoDichVis.ToListAsync();
            Assert.Contains(transactions, t => t.LoaiGiaoDich == "TEST_CREDIT" && t.TrangThai == "SIMULATED");
            Assert.All(transactions, t => Assert.NotEqual("COMPLETED", t.TrangThai));
            Assert.DoesNotContain(transactions, t => t.LoaiGiaoDich == "TOPUP");
        }

        [Fact]
        public async Task SimulatedCredit_RejectsFractionalVnd()
        {
            using var ctx = GetContext();
            var guard = new Mock<IDevelopmentTopUpAccessGuard>();
            guard.Setup(g => g.IsAllowed()).Returns(true);
            var service = new DevelopmentTopUpService(ctx, guard.Object);

            await Assert.ThrowsAsync<ArgumentException>(() => service.SimulateTopUpAsync("missing", 1.5m));
        }

        [Fact]
        public async Task SimulatedCredit_RejectsWhenDevelopmentGuardDeniesAccess()
        {
            using var ctx = GetContext();
            var guard = new Mock<IDevelopmentTopUpAccessGuard>();
            guard.Setup(g => g.IsAllowed()).Returns(false);
            var service = new DevelopmentTopUpService(ctx, guard.Object);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SimulateTopUpAsync("missing", 50000m));
            Assert.Empty(ctx.GiaoDichVis);
        }
    }
}
