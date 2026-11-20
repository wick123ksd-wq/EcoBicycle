using System;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.EntityFrameworkCore;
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
                ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "policy1", DonGiaApDung = 50000m, DonGiaGio = 50000m, IdTram = "station1", TenChinhSach = "Standard", TrangThai = "ACTIVE" });
                // Seed a bike for potential rental references
                ctx.XeDaps.Add(new XeDap { IdXe = "bike1", IdTram = "station1", MaQr = "QR-TEST-TOPUP-001", TrangThai = "AVAILABLE", TenXe = "Bike 1", LoaiXe = "Road", SoGhe = 1, GiamGia = 0m });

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
            ctx.KhoanNos.Add(new KhoanNo { IdKhoanNo = "debt1", IdPhieuThue = rental1.IdPhieuThue, SoTienBanDau = 30000m, SoTienConLai = 30000m, TrangThai = "UNPAID", NgayTao = DateTime.UtcNow.AddHours(-3) });
            ctx.KhoanNos.Add(new KhoanNo { IdKhoanNo = "debt2", IdPhieuThue = rental2.IdPhieuThue, SoTienBanDau = 20000m, SoTienConLai = 20000m, TrangThai = "UNPAID", NgayTao = DateTime.UtcNow.AddHours(-2) });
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
    }
}
