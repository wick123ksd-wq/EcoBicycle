using System;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public class RentalServiceTests
    {
        private EcoBicycleContext GetContext()
        {
            var ctx = TestContextFactory.CreateContext();

            // Seed required reference data if not already present
            if (!ctx.TramXes.Any())
            {
                ctx.TramXes.Add(new TramXe { IdTram = "station1", TenTram = "Main Station", DiaChi = "123 Street", TrangThai = "ACTIVE" });
            }
            if (!ctx.ChinhSachGiaThues.Any())
            {
                ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue
                {
                    IdChinhSach = "policy1",
                    DonGiaGio = 50000m,
                    NgayBatDau = DateTime.UtcNow.AddDays(-30)
                });
            }
            if (!ctx.XeDaps.Any())
            {
                ctx.XeDaps.Add(new XeDap { IdXe = "bike1", IdTram = "station1", MaQr = "QR-TEST-RENTAL-001", TrangThai = "AVAILABLE", TenXe = "Bike 1" });
            }
            ctx.SaveChanges();

            return ctx;
        }

        [Fact]
        public async Task SuccessfulRental_ShouldCreateRentalAndMarkBikeRented()
        {
            using var ctx = GetContext();
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = "acc1",
                HoTen = "John Doe",
                Email = "john@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123456789",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet1", IdTaiKhoan = taiKhoan.IdTaiKhoan, SoDuKhaDung = 100000m, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);
            ctx.SaveChanges();


// Using seeded bike from GetContext (already added in GetContext)
            var service = new RentalService(ctx);
            var rental = await service.RentBikeAsync(taiKhoan.IdTaiKhoan, "bike1");

            Assert.NotNull(rental);
            Assert.Equal("ACTIVE", rental.TrangThai);
            Assert.Equal(50000m, rental.DonGiaApDung);
            var rentedBike = await ctx.XeDaps.FirstAsync();
            Assert.Equal("RENTED", rentedBike.TrangThai);
        }

        [Fact]
        public async Task InactiveAccount_ShouldThrow()
        {
            using var ctx = GetContext();
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = "acc2",
                HoTen = "Jane",
                Email = "jane@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "INACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet2", IdTaiKhoan = taiKhoan.IdTaiKhoan, SoDuKhaDung = 100000m, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);
            ctx.SaveChanges();

            var service = new RentalService(ctx);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.RentBikeAsync(taiKhoan.IdTaiKhoan, "bike1"));
        }

        [Fact]
        public async Task OutstandingDebt_ShouldThrow()
        {
            using var ctx = GetContext();
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = "acc3",
                HoTen = "Bob",
                Email = "bob@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet3", IdTaiKhoan = taiKhoan.IdTaiKhoan, SoDuKhaDung = 100000m, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);
            // Create a dummy rental record to satisfy required foreign key
            ctx.PhieuThues.Add(new PhieuThue {
                IdPhieuThue = "debtPhieu",
                IdTaiKhoan = taiKhoan.IdTaiKhoan,
                IdXe = "bike1",
                IdChinhSach = "policy1",
                IdTramNhan = "station1",
                NgayThue = DateTime.UtcNow.AddDays(-1),
                TrangThai = "PAID"
            });
            // Add an unpaid debt linked to the dummy rental
            ctx.KhoanNos.Add(new KhoanNo {
                IdKhoanNo = "debt1",
                IdTaiKhoan = taiKhoan.IdTaiKhoan,
                IdPhieuThue = "debtPhieu",
                SoTienBanDau = 50000m,
                SoTienConLai = 30000m,
                TrangThai = "UNPAID",
                NgayTao = DateTime.UtcNow
            });
            ctx.SaveChanges();

            var service = new RentalService(ctx);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.RentBikeAsync(taiKhoan.IdTaiKhoan, "bike1"));
        }

        [Fact]
        public async Task DebtBelongingToAnotherCustomer_ShouldNotBlockRental()
        {
            using var ctx = GetContext();

            var customerA = new TaiKhoan
            {
                IdTaiKhoan = "customerA",
                HoTen = "Customer A",
                Email = "customerA@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var walletA = new ViDienTu
            {
                IdVi = "walletA",
                IdTaiKhoan = customerA.IdTaiKhoan,
                SoDuKhaDung = 100000m,
                NgayCapNhat = DateTime.UtcNow
            };
            customerA.ViDienTu = walletA;

            var customerB = new TaiKhoan
            {
                IdTaiKhoan = "customerB",
                HoTen = "Customer B",
                Email = "customerB@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var walletB = new ViDienTu
            {
                IdVi = "walletB",
                IdTaiKhoan = customerB.IdTaiKhoan,
                SoDuKhaDung = 50000m,
                NgayCapNhat = DateTime.UtcNow
            };
            customerB.ViDienTu = walletB;

            ctx.TaiKhoans.AddRange(customerA, customerB);
            ctx.ViDienTus.AddRange(walletA, walletB);
            ctx.PhieuThues.Add(new PhieuThue
            {
                IdPhieuThue = "customerADebtRental",
                IdTaiKhoan = customerA.IdTaiKhoan,
                IdXe = "bike1",
                IdChinhSach = "policy1",
                IdTramNhan = "station1",
                NgayThue = DateTime.UtcNow.AddDays(-1),
                TrangThai = "PAID"
            });
            ctx.KhoanNos.Add(new KhoanNo
            {
                IdKhoanNo = "customerADebt",
                IdTaiKhoan = customerA.IdTaiKhoan,
                IdPhieuThue = "customerADebtRental",
                SoTienBanDau = 50000m,
                SoTienConLai = 30000m,
                TrangThai = "UNPAID",
                NgayTao = DateTime.UtcNow
            });
            await ctx.SaveChangesAsync();

            var service = new RentalService(ctx);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RentBikeAsync(customerA.IdTaiKhoan, "bike1"));

            var rental = await service.RentBikeAsync(customerB.IdTaiKhoan, "bike1");

            Assert.Equal(customerB.IdTaiKhoan, rental.IdTaiKhoan);
            Assert.Equal("ACTIVE", rental.TrangThai);
            Assert.Equal("RENTED", (await ctx.XeDaps.FirstAsync()).TrangThai);
        }
        [Fact]
        public async Task InsufficientBalance_ShouldThrow()
        {
            using var ctx = GetContext();
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = "acc4",
                HoTen = "Alice",
                Email = "alice@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet4", IdTaiKhoan = taiKhoan.IdTaiKhoan, SoDuKhaDung = 30000m, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);
            ctx.SaveChanges();

            var service = new RentalService(ctx);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.RentBikeAsync(taiKhoan.IdTaiKhoan, "bike1"));
        }

        [Fact]
        public async Task UnavailableBike_ShouldThrow()
        {
            using var ctx = GetContext();
            // make bike rented already
            var bike = await ctx.XeDaps.FirstAsync();
            bike.TrangThai = "RENTED";
            ctx.SaveChanges();

            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = "acc5",
                HoTen = "Tom",
                Email = "tom@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet5", IdTaiKhoan = taiKhoan.IdTaiKhoan, SoDuKhaDung = 100000m, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);
            ctx.SaveChanges();

            var service = new RentalService(ctx);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.RentBikeAsync(taiKhoan.IdTaiKhoan, "bike1"));
        }

        [Fact]
        public async Task MultipleActiveRentals_ShouldThrow()
        {
            using var ctx = GetContext();
            var taiKhoan = new TaiKhoan
            {
                IdTaiKhoan = "acc6",
                HoTen = "Sam",
                Email = "sam@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            var wallet = new ViDienTu { IdVi = "wallet6", IdTaiKhoan = taiKhoan.IdTaiKhoan, SoDuKhaDung = 200000m, NgayCapNhat = DateTime.UtcNow };
            taiKhoan.ViDienTu = wallet;
            ctx.TaiKhoans.Add(taiKhoan);
            ctx.ViDienTus.Add(wallet);
            // first active rental
            ctx.PhieuThues.Add(new PhieuThue { IdPhieuThue = "rental1", IdTaiKhoan = taiKhoan.IdTaiKhoan, IdXe = "bike1", IdChinhSach = "policy1", IdTramNhan = "station1", NgayThue = DateTime.UtcNow.AddHours(-1), TrangThai = "ACTIVE" });
            ctx.SaveChanges();

            var service = new RentalService(ctx);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await service.RentBikeAsync(taiKhoan.IdTaiKhoan, "bike1"));
        }

        [Fact]
        public async Task NoEffectivePricingPolicy_ShouldThrow()
        {
            using var ctx = GetContext();
            var account = new TaiKhoan
            {
                IdTaiKhoan = "nopolicy",
                HoTen = "No Policy",
                Email = "nopolicy@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            ctx.TaiKhoans.Add(account);
            ctx.ViDienTus.Add(new ViDienTu
            {
                IdVi = "walletNoPolicy",
                IdTaiKhoan = account.IdTaiKhoan,
                SoDuKhaDung = 50000m,
                NgayCapNhat = DateTime.UtcNow
            });
            var policy = await ctx.ChinhSachGiaThues.FirstAsync();
            policy.NgayKetThuc = DateTime.UtcNow.AddDays(-1);
            await ctx.SaveChangesAsync();

            var service = new RentalService(ctx);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RentBikeAsync(account.IdTaiKhoan, "bike1"));
            Assert.Contains("No pricing policy", exception.Message);
        }

        [Fact]
        public async Task OverlappingEffectivePricingPolicies_ShouldThrow()
        {
            using var ctx = GetContext();
            ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue
            {
                IdChinhSach = "policy2",
                DonGiaGio = 60000m,
                NgayBatDau = DateTime.UtcNow.AddDays(-1)
            });
            var account = new TaiKhoan
            {
                IdTaiKhoan = "overlap",
                HoTen = "Overlap",
                Email = "overlap@example.com",
                MatKhauMaHoa = "pwd",
                SoDienThoai = "0123",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            };
            ctx.TaiKhoans.Add(account);
            ctx.ViDienTus.Add(new ViDienTu
            {
                IdVi = "walletOverlap",
                IdTaiKhoan = account.IdTaiKhoan,
                SoDuKhaDung = 50000m,
                NgayCapNhat = DateTime.UtcNow
            });
            await ctx.SaveChangesAsync();

            var service = new RentalService(ctx);
            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RentBikeAsync(account.IdTaiKhoan, "bike1"));
            Assert.Contains("Multiple pricing policies", exception.Message);
        }

        [Fact]
        public async Task RentByQr_ResolvesValidTokenAndCreatesRental()
        {
            using var ctx = GetContext();
            await AddCustomerAsync(ctx, "qr-customer", "wallet-qr", 50000m);

            var rental = await new RentalService(ctx).RentBikeByQrAsync("qr-customer", "QR-TEST-RENTAL-001");

            Assert.Equal("bike1", rental.IdXe);
            Assert.Equal("RENTED", (await ctx.XeDaps.SingleAsync()).TrangThai);
            Assert.Equal(1, await ctx.PhieuThues.CountAsync());
        }

        [Fact]
        public async Task GetBikeByQr_ReturnsSingleEffectiveHourlyPriceForConfirmationDisplay()
        {
            using var ctx = GetContext();

            var bike = await new RentalService(ctx).GetBikeByQrAsync("QR-TEST-RENTAL-001");

            Assert.NotNull(bike);
            Assert.Equal(50000m, bike.CurrentHourlyPrice);
        }

        [Fact]
        public async Task GetBikeByQr_DoesNotPresentPriceWhenPoliciesOverlap()
        {
            using var ctx = GetContext();
            ctx.ChinhSachGiaThues.Add(new ChinhSachGiaThue
            {
                IdChinhSach = "policy-preview-overlap",
                DonGiaGio = 60000m,
                NgayBatDau = DateTime.UtcNow.AddDays(-1)
            });
            await ctx.SaveChangesAsync();

            var bike = await new RentalService(ctx).GetBikeByQrAsync("QR-TEST-RENTAL-001");

            Assert.NotNull(bike);
            Assert.Null(bike.CurrentHourlyPrice);
        }

        [Fact]
        public async Task RentByQr_InvalidToken_ShouldThrowNotFoundArgumentException()
        {
            using var ctx = GetContext();

            await Assert.ThrowsAsync<ArgumentException>(
                () => new RentalService(ctx).RentBikeByQrAsync("customer", "not-a-bike-token"));
        }

        [Fact]
        public async Task RentByQr_UnavailableBike_ShouldThrowWithoutCreatingRental()
        {
            using var ctx = GetContext();
            await AddCustomerAsync(ctx, "qr-unavailable", "wallet-unavailable", 50000m);
            var bike = await ctx.XeDaps.SingleAsync();
            bike.TrangThai = "RENTED";
            await ctx.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new RentalService(ctx).RentBikeByQrAsync("qr-unavailable", bike.MaQr));
            Assert.Empty(await ctx.PhieuThues.ToListAsync());
        }

        [Theory]
        [InlineData("BROKEN")]
        [InlineData("SUSPENDED")]
        public async Task RentBike_BrokenOrSuspendedBike_ShouldThrowWithoutCreatingRental(string status)
        {
            using var ctx = GetContext();
            await AddCustomerAsync(ctx, "blocked-bike-customer-" + status, "blocked-bike-wallet-" + status, 50000m);
            var bike = await ctx.XeDaps.SingleAsync();
            bike.TrangThai = status;
            await ctx.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new RentalService(ctx).RentBikeAsync("blocked-bike-customer-" + status, bike.IdXe));

            Assert.Equal(status, await ctx.XeDaps.AsNoTracking().Select(x => x.TrangThai).SingleAsync());
            Assert.Empty(await ctx.PhieuThues.ToListAsync());
        }

        [Theory]
        [InlineData("BROKEN")]
        [InlineData("SUSPENDED")]
        public async Task RentByQr_BrokenOrSuspendedBike_ShouldThrowWithoutCreatingRental(string status)
        {
            using var ctx = GetContext();
            await AddCustomerAsync(ctx, "qr-blocked-customer-" + status, "qr-blocked-wallet-" + status, 50000m);
            var bike = await ctx.XeDaps.SingleAsync();
            bike.TrangThai = status;
            await ctx.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new RentalService(ctx).RentBikeByQrAsync("qr-blocked-customer-" + status, bike.MaQr));

            Assert.Equal(status, await ctx.XeDaps.AsNoTracking().Select(x => x.TrangThai).SingleAsync());
            Assert.Empty(await ctx.PhieuThues.ToListAsync());
        }

        [Fact]
        public async Task RentByQr_InactiveStation_ShouldThrowWithoutCreatingRental()
        {
            using var ctx = GetContext();
            await AddCustomerAsync(ctx, "qr-inactive-station", "wallet-inactive", 50000m);
            var station = await ctx.TramXes.SingleAsync();
            station.TrangThai = "INACTIVE";
            await ctx.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => new RentalService(ctx).RentBikeByQrAsync("qr-inactive-station", "QR-TEST-RENTAL-001"));
            Assert.Equal("AVAILABLE", (await ctx.XeDaps.SingleAsync()).TrangThai);
            Assert.Empty(await ctx.PhieuThues.ToListAsync());
        }

        [Fact]
        public async Task RentByQr_RechecksWalletDebtAndEffectivePolicy()
        {
            using var ctx = GetContext();
            var customer = await AddCustomerAsync(ctx, "qr-ineligible", "wallet-ineligible", 49999m);
            var service = new RentalService(ctx);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RentBikeByQrAsync(customer.IdTaiKhoan, "QR-TEST-RENTAL-001"));

            var wallet = await ctx.ViDienTus.SingleAsync(x => x.IdTaiKhoan == customer.IdTaiKhoan);
            wallet.SoDuKhaDung = 50000m;
            var rentalForDebt = new PhieuThue
            {
                IdPhieuThue = "qr-debt-rental", IdTaiKhoan = customer.IdTaiKhoan, IdXe = "bike1",
                IdChinhSach = "policy1", IdTramNhan = "station1", ThoiGianBatDau = DateTime.UtcNow.AddDays(-1),
                DonGiaApDung = 50000m, TrangThai = "COMPLETED"
            };
            ctx.PhieuThues.Add(rentalForDebt);
            ctx.KhoanNos.Add(new KhoanNo
            {
                IdKhoanNo = "qr-debt", IdTaiKhoan = customer.IdTaiKhoan, IdPhieuThue = rentalForDebt.IdPhieuThue,
                SoTienBanDau = 1000m, SoTienConLai = 1000m, TrangThai = "UNPAID", NgayTao = DateTime.UtcNow
            });
            await ctx.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RentBikeByQrAsync(customer.IdTaiKhoan, "QR-TEST-RENTAL-001"));
            Assert.Equal("AVAILABLE", (await ctx.XeDaps.SingleAsync()).TrangThai);
        }

        [Fact]
        public async Task RentByQr_RepeatedAttempt_CannotCreateDuplicateRental()
        {
            using var ctx = GetContext();
            await AddCustomerAsync(ctx, "qr-duplicate", "wallet-duplicate", 50000m);
            var service = new RentalService(ctx);
            await service.RentBikeByQrAsync("qr-duplicate", "QR-TEST-RENTAL-001");

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.RentBikeByQrAsync("qr-duplicate", "QR-TEST-RENTAL-001"));
            Assert.Equal(1, await ctx.PhieuThues.CountAsync());
        }

        [Fact]
        public async Task ConcurrentQrRentals_OnlyOneCustomerCanClaimTheSameBicycle()
        {
            const string connectionString = "Data Source=qr-rental-race;Mode=Memory;Cache=Shared";
            using var keepAlive = new SqliteConnection(connectionString);
            await keepAlive.OpenAsync();
            var options = new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options;
            await using (var seed = new EcoBicycleContext(options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TramXes.Add(new TramXe { IdTram = "race-station", TenTram = "Race Station", DiaChi = "Test", SucChua = 10, TrangThai = "ACTIVE" });
                seed.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "race-policy", DonGiaGio = 50000m, NgayBatDau = DateTime.UtcNow.AddDays(-1) });
                seed.XeDaps.Add(new XeDap { IdXe = "race-bike", IdTram = "race-station", MaQr = "QR-RACE", TenXe = "Race Bike", TrangThai = "AVAILABLE" });
                seed.TaiKhoans.AddRange(
                    MakeCustomer("race-customer-1", "race1@example.com"),
                    MakeCustomer("race-customer-2", "race2@example.com"));
                seed.ViDienTus.AddRange(
                    new ViDienTu { IdVi = "race-wallet-1", IdTaiKhoan = "race-customer-1", SoDuKhaDung = 50000m, NgayCapNhat = DateTime.UtcNow },
                    new ViDienTu { IdVi = "race-wallet-2", IdTaiKhoan = "race-customer-2", SoDuKhaDung = 50000m, NgayCapNhat = DateTime.UtcNow });
                await seed.SaveChangesAsync();
            }

            using var gate = new ManualResetEventSlim(false);
            async Task<bool> TryRent(string customerId)
            {
                await using var context = new EcoBicycleContext(options);
                var service = new RentalService(context);
                gate.Wait();
                try
                {
                    await service.RentBikeByQrAsync(customerId, "QR-RACE");
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            var first = Task.Run(() => TryRent("race-customer-1"));
            var second = Task.Run(() => TryRent("race-customer-2"));
            gate.Set();
            var results = await Task.WhenAll(first, second);

            Assert.Single(results, succeeded => succeeded);
            await using var verify = new EcoBicycleContext(options);
            Assert.Equal("RENTED", (await verify.XeDaps.SingleAsync()).TrangThai);
            Assert.Single(await verify.PhieuThues.ToListAsync());
        }

        [Fact]
        public async Task ConcurrentRentalsBySameCustomer_ForDifferentBicycles_OnlyOneCanSucceed()
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"same-customer-rentals-{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared
            }.ToString();
            using var keepAlive = new SqliteConnection(connectionString);
            await keepAlive.OpenAsync();
            var options = new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options;

            await using (var seed = new EcoBicycleContext(options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TramXes.Add(new TramXe { IdTram = "same-customer-station", TenTram = "Station", DiaChi = "Test", SucChua = 10, TrangThai = "ACTIVE" });
                seed.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "same-customer-policy", DonGiaGio = 50000m, NgayBatDau = DateTime.UtcNow.AddDays(-1) });
                seed.XeDaps.AddRange(
                    new XeDap { IdXe = "same-customer-bike-1", IdTram = "same-customer-station", MaQr = "QR-SAME-CUSTOMER-1", TenXe = "Bike 1", TrangThai = "AVAILABLE" },
                    new XeDap { IdXe = "same-customer-bike-2", IdTram = "same-customer-station", MaQr = "QR-SAME-CUSTOMER-2", TenXe = "Bike 2", TrangThai = "AVAILABLE" });
                seed.TaiKhoans.Add(MakeCustomer("same-customer", "same-customer@example.com"));
                seed.ViDienTus.Add(new ViDienTu { IdVi = "same-customer-wallet", IdTaiKhoan = "same-customer", SoDuKhaDung = 50000m, NgayCapNhat = DateTime.UtcNow });
                await seed.SaveChangesAsync();
            }

            var readyCount = 0;
            var workersReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var startGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            async Task<(string BikeId, Exception? Error)> TryRent(string bikeId)
            {
                await using var context = new EcoBicycleContext(options);
                var service = new RentalService(context);
                if (Interlocked.Increment(ref readyCount) == 2)
                    workersReady.TrySetResult(true);

                await WaitWithTimeoutAsync(startGate.Task, TimeSpan.FromSeconds(10),
                    "A rental worker timed out waiting for the shared start gate.");
                try
                {
                    await service.RentBikeAsync("same-customer", bikeId);
                    return (bikeId, null);
                }
                catch (Exception exception)
                {
                    return (bikeId, exception);
                }
            }

            var first = TryRent("same-customer-bike-1");
            var second = TryRent("same-customer-bike-2");
            (string BikeId, Exception? Error)[] outcomes;
            try
            {
                await WaitWithTimeoutAsync(workersReady.Task, TimeSpan.FromSeconds(10),
                    "Both independent rental workers did not become ready.");
                startGate.TrySetResult(true);
                outcomes = await WaitWithTimeoutAsync(Task.WhenAll(first, second), TimeSpan.FromSeconds(20),
                    "The concurrent rental workers did not finish within the timeout.");
            }
            finally
            {
                startGate.TrySetResult(true);
                await ObserveWorkerCompletionAsync(first);
                await ObserveWorkerCompletionAsync(second);
            }

            var successfulAttempt = Assert.Single(outcomes, outcome => outcome.Error == null);
            Assert.Single(outcomes, outcome => outcome.Error is InvalidOperationException);

            await using var verify = new EcoBicycleContext(options);
            var activeRental = await verify.PhieuThues.SingleAsync(r => r.TrangThai == "ACTIVE");
            var bicycles = await verify.XeDaps.ToListAsync();
            var rentedBicycle = Assert.Single(bicycles, bicycle => bicycle.TrangThai == "RENTED");
            var availableBicycle = Assert.Single(bicycles, bicycle => bicycle.TrangThai == "AVAILABLE");

            Assert.Equal(successfulAttempt.BikeId, activeRental.IdXe);
            Assert.Equal(rentedBicycle.IdXe, activeRental.IdXe);
            Assert.NotEqual(rentedBicycle.IdXe, availableBicycle.IdXe);
        }

        [Fact]
        public async Task RentalRacingWithReturnThatCreatesDebt_DoesNotCreateSecondRental()
        {
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = $"rental-return-race-{Guid.NewGuid():N}",
                Mode = SqliteOpenMode.Memory,
                Cache = SqliteCacheMode.Shared
            }.ToString();
            using var keepAlive = new SqliteConnection(connectionString);
            await keepAlive.OpenAsync();

            var rentalGate = new ActiveRentalQueryGateInterceptor();
            var rentalOptions = new DbContextOptionsBuilder<EcoBicycleContext>()
                .UseSqlite(connectionString)
                .AddInterceptors(rentalGate)
                .Options;
            var returnSignal = new CommandStartedInterceptor();
            var returnOptions = new DbContextOptionsBuilder<EcoBicycleContext>()
                .UseSqlite(connectionString)
                .AddInterceptors(returnSignal)
                .Options;
            var returnWorkerReady = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var returnStartGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var now = DateTime.UtcNow;

            await using (var seed = new EcoBicycleContext(new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TramXes.Add(new TramXe { IdTram = "rental-return-station", TenTram = "Station", DiaChi = "Test", SucChua = 10, TrangThai = "ACTIVE" });
                seed.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "rental-return-policy", DonGiaGio = 50000m, NgayBatDau = now.AddDays(-1) });
                seed.XeDaps.AddRange(
                    new XeDap { IdXe = "rental-return-bike-1", IdTram = "rental-return-station", MaQr = "QR-RETURN-RACE-1", TenXe = "Currently rented bike", TrangThai = "RENTED" },
                    new XeDap { IdXe = "rental-return-bike-2", IdTram = "rental-return-station", MaQr = "QR-RETURN-RACE-2", TenXe = "Available bike", TrangThai = "AVAILABLE" });
                seed.TaiKhoans.Add(MakeCustomer("rental-return-customer", "rental-return-customer@example.com"));
                seed.ViDienTus.Add(new ViDienTu { IdVi = "rental-return-wallet", IdTaiKhoan = "rental-return-customer", SoDuKhaDung = 50000m, NgayCapNhat = now });
                seed.PhieuThues.Add(new PhieuThue
                {
                    IdPhieuThue = "rental-return-active-rental", IdTaiKhoan = "rental-return-customer", IdXe = "rental-return-bike-1",
                    IdChinhSach = "rental-return-policy", IdTramNhan = "rental-return-station", ThoiGianBatDau = now.AddHours(-2),
                    DonGiaApDung = 50000m, TrangThai = "ACTIVE"
                });
                await seed.SaveChangesAsync();
            }

            async Task<Exception?> AttemptRentalAsync()
            {
                await using var context = new EcoBicycleContext(rentalOptions);
                try
                {
                    await new RentalService(context).RentBikeAsync("rental-return-customer", "rental-return-bike-2");
                    return null;
                }
                catch (Exception exception)
                {
                    return exception;
                }
            }

            async Task ReturnBikeAsync()
            {
                await using var context = new EcoBicycleContext(returnOptions);
                returnWorkerReady.TrySetResult(true);
                await WaitWithTimeoutAsync(returnStartGate.Task, TimeSpan.FromSeconds(10),
                    "The return worker timed out waiting for its start gate.");
                await new ReturnService(context, new EcoBicycle.Tests.Utilities.FixedClock(now))
                    .ReturnBikeAsync("rental-return-active-rental", "rental-return-customer");
            }

            var rentalTask = AttemptRentalAsync();
            Task? returnTask = null;
            try
            {
                await WaitWithTimeoutAsync(rentalGate.Reached.Task, TimeSpan.FromSeconds(10),
                    "The rental did not reach the active-rental query interception point.");

                returnTask = ReturnBikeAsync();
                await WaitWithTimeoutAsync(returnWorkerReady.Task, TimeSpan.FromSeconds(10),
                    "The return worker did not become ready before the race started.");
                returnStartGate.TrySetResult(true);

                // With the shared customer lock, return cannot reach the database while
                // rental is paused after its debt check. Without it, let the return commit
                // before the stale rental continues to its active-rental check. The
                // bounded negative observation is not proof of lock blockage: without a
                // production hook, the return's exact semaphore-wait state is not visible.
                var returnReachedDatabase = false;
                try
                {
                    await WaitWithTimeoutAsync(returnSignal.Reached.Task, TimeSpan.FromSeconds(2),
                        "No return database command was observed during the bounded race window.");
                    returnReachedDatabase = true;
                }
                catch (TimeoutException)
                {
                    // Expected when the rental owns the shared customer lock; this is
                    // only a bounded observation, not a deterministic lock-state check.
                }

                if (returnReachedDatabase)
                    await WaitWithTimeoutAsync(returnTask, TimeSpan.FromSeconds(10),
                        "The return did not finish after reaching the database.");

                rentalGate.Continue.TrySetResult(true);

                var rentalOutcome = await WaitWithTimeoutAsync(rentalTask, TimeSpan.FromSeconds(20),
                    "The rental worker did not finish after releasing its interception gate.");
                await WaitWithTimeoutAsync(returnTask, TimeSpan.FromSeconds(20),
                    "The return worker did not finish after the rental gate was released.");

                Assert.IsType<InvalidOperationException>(rentalOutcome);
                await using var verify = new EcoBicycleContext(returnOptions);
                var completedRental = await verify.PhieuThues.SingleAsync(r => r.IdPhieuThue == "rental-return-active-rental");
                Assert.Equal("COMPLETED", completedRental.TrangThai);
                Assert.Equal(0m, (await verify.ViDienTus.SingleAsync(v => v.IdTaiKhoan == "rental-return-customer")).SoDuKhaDung);
                var debt = await verify.KhoanNos.SingleAsync(k => k.IdTaiKhoan == "rental-return-customer");
                Assert.Equal(50000m, debt.SoTienConLai);
                Assert.Empty(await verify.PhieuThues.Where(r => r.IdTaiKhoan == "rental-return-customer" && r.TrangThai == "ACTIVE").ToListAsync());
                Assert.Equal("AVAILABLE", (await verify.XeDaps.SingleAsync(b => b.IdXe == "rental-return-bike-2")).TrangThai);
            }
            finally
            {
                returnStartGate.TrySetResult(true);
                rentalGate.Continue.TrySetResult(true);
                await ObserveWorkerCompletionAsync(rentalTask);
                await ObserveWorkerCompletionAsync(returnTask);
            }
        }

        private static async Task WaitWithTimeoutAsync(Task task, TimeSpan timeout, string timeoutMessage)
        {
            try
            {
                await task.WaitAsync(timeout);
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(timeoutMessage, exception);
            }
        }

        private static async Task<T> WaitWithTimeoutAsync<T>(Task<T> task, TimeSpan timeout, string timeoutMessage)
        {
            try
            {
                return await task.WaitAsync(timeout);
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException(timeoutMessage, exception);
            }
        }

        private static async Task ObserveWorkerCompletionAsync(Task? task)
        {
            if (task == null)
                return;

            try
            {
                await task.WaitAsync(TimeSpan.FromSeconds(10));
            }
            catch
            {
                // The main test path reports worker failures. Cleanup only releases gates
                // and observes any remaining task faults without masking that result.
            }
        }

        private sealed class ActiveRentalQueryGateInterceptor : DbCommandInterceptor
        {
            private int _hasPaused;

            public TaskCompletionSource<bool> Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> Continue { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<DbDataReader> result,
                CancellationToken cancellationToken = default)
            {
                await PauseIfActiveRentalQueryAsync(command, cancellationToken);
                return await base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
            }

            public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<object> result,
                CancellationToken cancellationToken = default)
            {
                await PauseIfActiveRentalQueryAsync(command, cancellationToken);
                return await base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
            }

            private async Task PauseIfActiveRentalQueryAsync(DbCommand command, CancellationToken cancellationToken)
            {
                var sql = command.CommandText;
                if (sql.Contains("PHIEU_THUE", StringComparison.OrdinalIgnoreCase) &&
                    !sql.Contains("KHOAN_NO", StringComparison.OrdinalIgnoreCase) &&
                    Interlocked.Exchange(ref _hasPaused, 1) == 0)
                {
                    Reached.TrySetResult(true);
                    await Continue.Task.WaitAsync(cancellationToken);
                }
            }
        }

        private sealed class CommandStartedInterceptor : DbCommandInterceptor
        {
            public TaskCompletionSource<bool> Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<DbDataReader> result,
                CancellationToken cancellationToken = default)
            {
                Reached.TrySetResult(true);
                return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
            }

            public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<object> result,
                CancellationToken cancellationToken = default)
            {
                Reached.TrySetResult(true);
                return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
            }
        }

        private static async Task<TaiKhoan> AddCustomerAsync(EcoBicycleContext context, string accountId, string walletId, decimal balance)
        {
            var customer = MakeCustomer(accountId, $"{accountId}@example.com");
            context.TaiKhoans.Add(customer);
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = walletId, IdTaiKhoan = accountId, SoDuKhaDung = balance, NgayCapNhat = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
            return customer;
        }

        private static TaiKhoan MakeCustomer(string accountId, string email) => new()
        {
            IdTaiKhoan = accountId, HoTen = accountId, Email = email, MatKhauMaHoa = "pwd",
            SoDienThoai = "0123456789", VaiTro = "CUSTOMER", TrangThai = "ACTIVE", NgayTao = DateTime.UtcNow
        };
    }
}
