using System;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.EntityFrameworkCore;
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
    }
}
