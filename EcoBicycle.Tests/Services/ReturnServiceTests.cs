using System;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using EcoBicycle.Tests.Utilities;

// inside test methods replace service creation


namespace EcoBicycle.Tests.Services
{
    public class ReturnServiceTests
    {
        private EcoBicycleContext GetContext()
        {
            var ctx = TestContextFactory.CreateContext();

            // Seed required reference data
            if (!ctx.TramXes.Any())
                ctx.TramXes.Add(new TramXe { IdTram = "station1", TenTram = "Main Station", DiaChi = "123 St", TrangThai = "ACTIVE" });
            if (!ctx.ChinhSachGiaThues.Any())
                ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "policy1", DonGiaApDung = 50000m, DonGiaGio = 50000m, IdTram = "station1", TenChinhSach = "Standard", TrangThai = "ACTIVE" });
            if (!ctx.XeDaps.Any())
                ctx.XeDaps.Add(new XeDap { IdXe = "bike1", IdTram = "station1", MaQr = "QR-TEST-RETURN-001", TrangThai = "RENTED", TenXe = "Bike 1", LoaiXe = "Road", SoGhe = 1, GiamGia = 0m });

            ctx.SaveChanges();
            return ctx;
        }

        private PhieuThue CreateActiveRental(EcoBicycleContext ctx, string taiKhoanId, decimal walletBalance, DateTime startTime)
        {
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = taiKhoanId,
                HoTen = "John",
                Email = "john@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123456789",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet" + taiKhoanId, IdTaiKhoan = taiKhoanId, SoDuKhaDung = walletBalance, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);

            var rental = new PhieuThue
            {
                IdPhieuThue = "rental" + taiKhoanId,
                IdTaiKhoan = taiKhoanId,
                IdXe = "bike1",
                IdChinhSach = "policy1",
                IdTramNhan = "station1",
                NgayThue = startTime,
                TrangThai = "ACTIVE",
                ThoiGianBatDau = startTime,
                DonGiaApDung = 50000m, // Use policy price snapshot
                // ThoiGianKetThuc null until return
            };
            ctx.PhieuThues.Add(rental);
            ctx.SaveChanges();
            return rental;
        }

        [Fact]
        public async Task SuccessfulReturn_WithSufficientBalance()
        {
            using var ctx = GetContext();
            // Rental started 1 hour ago, cost = 2 * 50000 = 100000 after rounding up
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "acc1", 200000m, now.AddHours(-1.2));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);

            Assert.NotNull(result);
            Assert.Equal("COMPLETED", result.TrangThai);
            Assert.Equal(100000m, result.ChiPhiThucTe);
            var bike = await ctx.XeDaps.FirstAsync();
            Assert.Equal("AVAILABLE", bike.TrangThai);
            var wallet = await ctx.ViDienTus.FirstAsync();
            Assert.Equal(100000m, wallet.SoDuKhaDung);
            // No debt should be created
            Assert.Empty(ctx.KhoanNos);
        }

        [Fact]
        public async Task InsufficientBalance_CreatesDebt()
        {
            using var ctx = GetContext();
            // Rental started 2 hours ago => rounded 2h, cost 100000
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "acc2", 30000m, now.AddHours(-2.0));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);

            Assert.NotNull(result);
            Assert.Equal("COMPLETED", result.TrangThai);
            Assert.Equal(100000m, result.ChiPhiThucTe);
            var wallet = await ctx.ViDienTus.FirstAsync();
            Assert.Equal(0m, wallet.SoDuKhaDung);
            var debt = await ctx.KhoanNos.FirstAsync();
            Assert.Equal(70000m, debt.SoTienConLai);
            Assert.Equal(rental.IdPhieuThue, debt.IdPhieuThue);
        }

        [Fact]
        public async Task DuplicateReturn_Throws()
        {
            using var ctx = GetContext();
            var rental = CreateActiveRental(ctx, "acc3", 200000m, DateTime.UtcNow.AddHours(-1));
            var fixedClock = new FixedClock(DateTime.UtcNow);
            var service = new ReturnService(ctx, fixedClock);
            await service.ReturnBikeAsync(rental.IdPhieuThue);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue));
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue));
        }

        // New billing tests
        [Fact]
        public async Task Billing_ExactlyOneHour_BilledOneHour()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "billing1", 50000m, now.AddHours(-1));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            Assert.Equal(50000m, result.ChiPhiThucTe);
        }

        [Fact]
        public async Task Billing_OneHourOneMinute_BilledTwoHours()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "billing2", 120000m, now.AddHours(-1).AddMinutes(-1));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            Assert.Equal(100000m, result.ChiPhiThucTe); // 2 hours * 50000
        }

        [Fact]
        public async Task Billing_OneHourThirtyMinutes_BilledTwoHours()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "billing3", 150000m, now.AddHours(-1).AddMinutes(-30));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            Assert.Equal(100000m, result.ChiPhiThucTe);
        }

        [Fact]
        public async Task Billing_ExactlyTwoHours_BilledTwoHours()
        {
            var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "billing4", 200000m, now.AddHours(-2));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            Assert.Equal(100000m, result.ChiPhiThucTe);
        }

        [Fact]
        public async Task Billing_TwoHoursOneMinute_BilledThreeHours()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "billing5", 300000m, now.AddHours(-2).AddMinutes(-1));
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            Assert.Equal(150000m, result.ChiPhiThucTe); // 3 * 50000
        }

        [Fact]
        public async Task Billing_OneTickBeyondHour_BilledNextHour()
        {
            var ctx = GetContext();
            var now = DateTime.UtcNow;
            var start = now.AddHours(-1).AddTicks(-1); // just over 1 hour ago
            var rental = CreateActiveRental(ctx, "billing6", 120000m, start);
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            Assert.Equal(100000m, result.ChiPhiThucTe);
        }

        [Fact]
        public async Task Billing_ZeroDuration_Throws()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "zero", 50000m, now);
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue));
        }

        [Fact]
        public async Task Billing_NegativeDuration_Throws()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "neg", 50000m, now.AddMinutes(5)); // start in future
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue));
        }

        [Fact]
        public async Task MissingStartTime_Throws()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var taiKhoanId = "missing";

            // Create rental with default start time
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = taiKhoanId,
                HoTen = "John",
                Email = "john@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123456789",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = now
            };
            var wallet = new ViDienTu { IdVi = "wallet" + taiKhoanId, IdTaiKhoan = taiKhoanId, SoDuKhaDung = 50000m, NgayCapNhat = now };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);

            var rental = new PhieuThue
            {
                IdPhieuThue = "rental" + taiKhoanId,
                IdTaiKhoan = taiKhoanId,
                IdXe = "bike1",
                IdChinhSach = "policy1",
                IdTramNhan = "station1",
                NgayThue = now,
                TrangThai = "ACTIVE",
                // ThoiGianBatDau left as default (DateTime.MinValue)
                DonGiaApDung = 50000m
            };
            ctx.PhieuThues.Add(rental);
            ctx.SaveChanges();

            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue));
        }

        [Fact]
        public async Task HistoricalPricing_NotAffectedByPolicyChange()
        {
            var ctx = GetContext();
            var now = DateTime.UtcNow;
            // Rental with specific price snapshot
            var rental = CreateActiveRental(ctx, "hist", 200000m, now.AddHours(-1));
            // Change current policy price
            var policy = await ctx.ChinhSachGiaThues.FirstAsync();
            policy.DonGiaGio = 90000m;
            policy.DonGiaApDung = 90000m;
            await ctx.SaveChangesAsync();

            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue);
            Assert.NotNull(result);
            // Should still use rental.DonGiaApDung = 50000m * 1 hour = 50000m
            Assert.Equal(50000m, result.ChiPhiThucTe);
        }

        // End of added tests

    }
}
