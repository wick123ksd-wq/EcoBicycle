using System;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.Data.Sqlite;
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
                ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "policy1", DonGiaGio = 50000m, NgayBatDau = DateTime.UtcNow.AddDays(-30) });
            if (!ctx.XeDaps.Any())
                ctx.XeDaps.Add(new XeDap { IdXe = "bike1", IdTram = "station1", MaQr = "QR-TEST-RETURN-001", TrangThai = "RENTED", TenXe = "Bike 1" });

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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);

            Assert.NotNull(result);
            Assert.Equal("COMPLETED", result.TrangThai);
            Assert.Equal(100000m, result.ChiPhiThucTe);
            var bike = await ctx.XeDaps.FirstAsync();
            Assert.Equal("AVAILABLE", bike.TrangThai);
            Assert.Equal("station1", bike.IdTram);
            var wallet = await ctx.ViDienTus.FirstAsync();
            Assert.Equal(100000m, wallet.SoDuKhaDung);
            // No debt should be created
            Assert.Empty(ctx.KhoanNos);
        }

        [Fact]
        public async Task Return_RejectsRentalOwnedByAnotherCustomer()
        {
            using var ctx = GetContext();
            var rental = CreateActiveRental(ctx, "owner1", 100000m, DateTime.UtcNow.AddMinutes(-30));
            var service = new ReturnService(ctx, new FixedClock(DateTime.UtcNow));

            await Assert.ThrowsAsync<ArgumentException>(() => service.ReturnBikeAsync(rental.IdPhieuThue, "different-customer"));

            Assert.Equal("ACTIVE", (await ctx.PhieuThues.SingleAsync()).TrangThai);
            Assert.Equal(100000m, (await ctx.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(ctx.GiaoDichVis);
        }

        [Fact]
        public async Task Return_UsesSavedHourlyPriceWhenNoPolicyIsCurrentlyEffective()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "no-effective-policy", 100000m, now.AddMinutes(-30));
            var policy = await ctx.ChinhSachGiaThues.SingleAsync();
            policy.NgayBatDau = now.AddDays(1);
            await ctx.SaveChangesAsync();
            var service = new ReturnService(ctx, new FixedClock(now));

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);

            Assert.Equal(50000m, result.ChiPhiThucTe);
            Assert.Equal(50000m, result.DonGiaApDung);
        }

        [Fact]
        public async Task Return_SucceedsWhenRentalStationHasBeenDeactivated()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "inactive-station-return", 100000m, now.AddMinutes(-30));
            var station = await ctx.TramXes.SingleAsync(s => s.IdTram == "station1");
            station.TrangThai = "INACTIVE";
            await ctx.SaveChangesAsync();

            var result = await new ReturnService(ctx, new FixedClock(now))
                .ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);

            Assert.Equal("COMPLETED", result.TrangThai);
            var bike = await ctx.XeDaps.SingleAsync(x => x.IdXe == rental.IdXe);
            Assert.Equal("AVAILABLE", bike.TrangThai);
            Assert.Equal("station1", bike.IdTram);
            Assert.Equal("INACTIVE", (await ctx.TramXes.SingleAsync(s => s.IdTram == bike.IdTram)).TrangThai);
        }

        [Theory]
        [InlineData("BROKEN")]
        [InlineData("SUSPENDED")]
        public async Task Return_PreservesMaintenanceStatusIfAlreadySet(string maintenanceStatus)
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "maintenance-return-" + maintenanceStatus, 100000m, now.AddMinutes(-30));
            var bike = await ctx.XeDaps.SingleAsync(x => x.IdXe == rental.IdXe);
            bike.TrangThai = maintenanceStatus;
            await ctx.SaveChangesAsync();

            var returned = await new ReturnService(ctx, new FixedClock(now))
                .ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);

            Assert.Equal("COMPLETED", returned.TrangThai);
            Assert.Equal(maintenanceStatus,
                await ctx.XeDaps.AsNoTracking().Where(x => x.IdXe == rental.IdXe).Select(x => x.TrangThai).SingleAsync());
        }

        [Fact]
        public async Task ConcurrentReturns_OnlyOneRequestCanChargeTheRental()
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"ReturnConcurrency_{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared
            }.ToString();
            using var anchor = new SqliteConnection(connectionString);
            await anchor.OpenAsync();
            var options = new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options;
            var now = DateTime.UtcNow;
            const string accountId = "concurrent-customer";
            const string rentalId = "concurrent-rental";

            using (var seed = new EcoBicycleContext(options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TramXes.Add(new TramXe { IdTram = "station1", TenTram = "Station", DiaChi = "Address", SucChua = 5, TrangThai = "ACTIVE" });
                seed.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "policy1", DonGiaGio = 50000m, NgayBatDau = now.AddDays(-1) });
                seed.XeDaps.Add(new XeDap { IdXe = "bike1", IdTram = "station1", MaQr = "QR-RETURN-CONCURRENT", TenXe = "Bike", TrangThai = "RENTED" });
                seed.TaiKhoans.Add(new TaiKhoan
                {
                    IdTaiKhoan = accountId, HoTen = "Customer", Email = "concurrent@example.com", MatKhauMaHoa = "hash",
                    VaiTro = "CUSTOMER", TrangThai = "ACTIVE", NgayTao = now
                });
                seed.ViDienTus.Add(new ViDienTu { IdVi = "wallet1", IdTaiKhoan = accountId, SoDuKhaDung = 200000m, NgayCapNhat = now });
                seed.PhieuThues.Add(new PhieuThue
                {
                    IdPhieuThue = rentalId, IdTaiKhoan = accountId, IdXe = "bike1", IdChinhSach = "policy1",
                    IdTramNhan = "station1", ThoiGianBatDau = now.AddHours(-2), DonGiaApDung = 50000m, TrangThai = "ACTIVE"
                });
                await seed.SaveChangesAsync();
            }

            async Task<Exception?> AttemptReturnAsync()
            {
                try
                {
                    using var context = new EcoBicycleContext(options);
                    var service = new ReturnService(context, new FixedClock(now));
                    await service.ReturnBikeAsync(rentalId, accountId);
                    return null;
                }
                catch (Exception exception)
                {
                    return exception;
                }
            }

            var outcomes = await Task.WhenAll(AttemptReturnAsync(), AttemptReturnAsync());

            Assert.Single(outcomes, outcome => outcome == null);
            Assert.Single(outcomes, outcome => outcome != null);
            using var verification = new EcoBicycleContext(options);
            Assert.Equal("COMPLETED", (await verification.PhieuThues.SingleAsync()).TrangThai);
            Assert.Equal(100000m, (await verification.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Single(await verification.GiaoDichVis.Where(t => t.LoaiGiaoDich == "RETURN").ToListAsync());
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);

            Assert.NotNull(result);
            Assert.Equal("COMPLETED", result.TrangThai);
            Assert.Equal(100000m, result.ChiPhiThucTe);
            var wallet = await ctx.ViDienTus.FirstAsync();
            Assert.Equal(0m, wallet.SoDuKhaDung);
            var debt = await ctx.KhoanNos.FirstAsync();
            Assert.Equal(70000m, debt.SoTienConLai);
            Assert.Equal("acc2", debt.IdTaiKhoan);
            Assert.Equal(rental.IdPhieuThue, debt.IdPhieuThue);
        }

        [Fact]
        public async Task DuplicateReturn_Throws()
        {
            using var ctx = GetContext();
            var rental = CreateActiveRental(ctx, "acc3", 200000m, DateTime.UtcNow.AddHours(-1));
            var fixedClock = new FixedClock(DateTime.UtcNow);
            var service = new ReturnService(ctx, fixedClock);
            await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan));
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan));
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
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

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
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

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan));
        }

        [Fact]
        public async Task Billing_NegativeDuration_Throws()
        {
            using var ctx = GetContext();
            var now = DateTime.UtcNow;
            var rental = CreateActiveRental(ctx, "neg", 50000m, now.AddMinutes(5)); // start in future
            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan));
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

            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan));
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
            await ctx.SaveChangesAsync();

            var fixedClock = new FixedClock(now);
            var service = new ReturnService(ctx, fixedClock);

            var result = await service.ReturnBikeAsync(rental.IdPhieuThue, rental.IdTaiKhoan);
            Assert.NotNull(result);
            // Should still use rental.DonGiaApDung = 50000m * 1 hour = 50000m
            Assert.Equal(50000m, result.ChiPhiThucTe);
        }

        // End of added tests

    }
}
