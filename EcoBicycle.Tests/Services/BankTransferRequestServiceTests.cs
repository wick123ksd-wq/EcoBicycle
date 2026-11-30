using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public class BankTransferRequestServiceTests
    {
        [Fact]
        public async Task CreateRequest_StartsPendingAndDoesNotChangeWalletOrLedger()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var service = CreateService(context);

            var request = await service.CreateAsync(customer.IdTaiKhoan, 75000m, null, null);

            Assert.Equal("PENDING", request.TrangThai);
            Assert.StartsWith("ECO", request.MaChuyenKhoan);
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task UploadEvidence_LeavesRequestPendingAndNeverCreditsWallet()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 25000m, null, null);

            var updated = await service.UploadEvidenceAsync(customer.IdTaiKhoan, request.IdYeuCauNapTien,
                "CUSTOMER-REF-1", new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "PaymentSlip", "slip.png"));

            Assert.Equal("PENDING", updated.TrangThai);
            Assert.Equal("CUSTOMER-REF-1", updated.MaGiaoDichKhachHang);
            Assert.NotNull(updated.TenTepBienLai);
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task UploadEvidence_CannotReplaceEvidenceAlreadySubmitted()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 25000m, null, null);
            await service.UploadEvidenceAsync(customer.IdTaiKhoan, request.IdYeuCauNapTien, "CUSTOMER-REF-1",
                new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "PaymentSlip", "first.png"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.UploadEvidenceAsync(
                customer.IdTaiKhoan, request.IdYeuCauNapTien, "CHANGED-REFERENCE",
                new FormFile(new MemoryStream(new byte[] { 2 }), 0, 1, "PaymentSlip", "second.png")));

            context.ChangeTracker.Clear();
            var saved = await context.YeuCauNapTiens.SingleAsync();
            Assert.Equal("PENDING", saved.TrangThai);
            Assert.Equal("CUSTOMER-REF-1", saved.MaGiaoDichKhachHang);
            Assert.Equal(request.TenTepBienLai, saved.TenTepBienLai);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task CustomerCannotUploadEvidenceForAnotherCustomersRequest()
        {
            using var context = CreateContextWithAccounts();
            context.TaiKhoans.Add(MakeAccount("other-customer", "other-customer@example.com", "CUSTOMER"));
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = "other-wallet", IdTaiKhoan = "other-customer", SoDuKhaDung = 73000m, NgayCapNhat = DateTime.UtcNow
            });
            var foreignRequest = new YeuCauNapTien
            {
                IdYeuCauNapTien = "other-customer-request", IdTaiKhoan = "other-customer", SoTien = 20000m,
                MaChuyenKhoan = "ECO-OTHER-CUSTOMER", TrangThai = "PENDING", NgayTao = DateTime.UtcNow
            };
            context.YeuCauNapTiens.AddRange(
                new YeuCauNapTien
                {
                    IdYeuCauNapTien = "topup-customer-request", IdTaiKhoan = "topup-customer", SoTien = 15000m,
                    MaChuyenKhoan = "ECO-OWN-CUSTOMER", TrangThai = "PENDING", NgayTao = DateTime.UtcNow
                },
                foreignRequest);
            await context.SaveChangesAsync();

            var evidenceStore = new CountingEvidenceStore();
            var service = CreateService(context, evidenceStore);
            await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UploadEvidenceAsync(
                "topup-customer", foreignRequest.IdYeuCauNapTien, "ATTEMPTED-FOREIGN-REF",
                new FormFile(new MemoryStream([137, 80, 78, 71, 13, 10, 26, 10]), 0, 8, "PaymentSlip", "slip.png")));

            Assert.Equal(0, evidenceStore.SaveCalls);
            context.ChangeTracker.Clear();
            var savedRequests = await context.YeuCauNapTiens.OrderBy(x => x.IdYeuCauNapTien).ToListAsync();
            Assert.Equal(2, savedRequests.Count);
            Assert.All(savedRequests, saved =>
            {
                Assert.Equal("PENDING", saved.TrangThai);
                Assert.Null(saved.TenTepBienLai);
                Assert.Null(saved.MaGiaoDichKhachHang);
            });
            var balances = await context.ViDienTus.OrderBy(x => x.IdTaiKhoan).Select(x => x.SoDuKhaDung).ToListAsync();
            Assert.Equal(new[] { 73000m, 50000m }, balances);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task Approval_RejectsEvidenceSnapshotThatChangedAfterReviewPageWasLoaded()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 25000m, null, null);
            var staleEvidenceSnapshot = request.TenTepBienLai;

            await service.UploadEvidenceAsync(customer.IdTaiKhoan, request.IdYeuCauNapTien, "CUSTOMER-REF",
                new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "PaymentSlip", "slip.png"));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApproveAsync(
                request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "BIDV-REF", staleEvidenceSnapshot));
            Assert.Equal("PENDING", (await context.YeuCauNapTiens.SingleAsync()).TrangThai);
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());

            await service.ApproveAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "BIDV-REF", request.TenTepBienLai);
            context.ChangeTracker.Clear();
            Assert.Equal("APPROVED", (await context.YeuCauNapTiens.SingleAsync()).TrangThai);
        }

        [Fact]
        public async Task ApproveVerifiedRequest_RecordsAdminAndCreditsWithinLedger()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, "CUS-REF", null);

            await service.ApproveAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "BIDV-VERIFIED-300");

            context.ChangeTracker.Clear();
            var saved = await context.YeuCauNapTiens.SingleAsync();
            Assert.Equal("APPROVED", saved.TrangThai);
            Assert.Equal(admin.IdTaiKhoan, saved.IdAdminXuLy);
            Assert.NotNull(saved.NgayXuLy);
            Assert.Equal("BIDV-VERIFIED-300", saved.MaGiaoDichXacNhan);
            Assert.NotNull(saved.IdGiaoDichVi);
            Assert.Equal(80000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            var ledger = await context.GiaoDichVis.SingleAsync();
            Assert.Equal("TOPUP", ledger.LoaiGiaoDich);
            Assert.Equal("COMPLETED", ledger.TrangThai);
            Assert.Equal(30000m, ledger.SoTien);
            Assert.Equal(saved.IdGiaoDichVi, ledger.IdGiaoDich);
        }

        [Fact]
        public async Task ApprovalRejectsSuccessStatusLabelAsBankReferenceWithoutChangingFinancialState()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, null, null);

            var error = await Assert.ThrowsAsync<ArgumentException>(() => service.ApproveAsync(
                request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "Thành công", request.TenTepBienLai));

            Assert.Contains("status label", error.Message, StringComparison.OrdinalIgnoreCase);
            context.ChangeTracker.Clear();
            var saved = await context.YeuCauNapTiens.SingleAsync();
            Assert.Equal("PENDING", saved.TrangThai);
            Assert.Null(saved.MaGiaoDichXacNhan);
            Assert.Null(saved.IdGiaoDichVi);
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task ReusingVerifiedBankReferenceForAnotherRequestDoesNotCreditSecondCustomer()
        {
            using var context = CreateContextWithAccounts();
            const string secondCustomerId = "topup-second-customer";
            const string secondWalletId = "topup-second-wallet";
            context.TaiKhoans.Add(MakeAccount(secondCustomerId, "topup-second@example.com", "CUSTOMER"));
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = secondWalletId, IdTaiKhoan = secondCustomerId, SoDuKhaDung = 73000m, NgayCapNhat = DateTime.UtcNow
            });
            await context.SaveChangesAsync();

            var customers = await context.TaiKhoans.Where(x => x.VaiTro == "CUSTOMER").OrderBy(x => x.IdTaiKhoan).ToListAsync();
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var firstRequest = await service.CreateAsync(customers[0].IdTaiKhoan, 30000m, null, null);
            var secondRequest = await service.CreateAsync(secondCustomerId, 20000m, null, null);
            const string verifiedReference = "BIDV-SHARED-REFERENCE";

            await service.ApproveAsync(firstRequest.IdYeuCauNapTien, admin.IdTaiKhoan, true, verifiedReference);
            await Assert.ThrowsAsync<VerifiedBankReferenceAlreadyUsedException>(() => service.ApproveAsync(
                secondRequest.IdYeuCauNapTien, admin.IdTaiKhoan, true, verifiedReference));

            context.ChangeTracker.Clear();
            var savedSecondRequest = await context.YeuCauNapTiens.SingleAsync(x => x.IdYeuCauNapTien == secondRequest.IdYeuCauNapTien);
            Assert.Equal("PENDING", savedSecondRequest.TrangThai);
            Assert.Null(savedSecondRequest.MaGiaoDichXacNhan);
            Assert.Null(savedSecondRequest.IdGiaoDichVi);
            Assert.Equal(73000m, await context.ViDienTus.Where(x => x.IdVi == secondWalletId)
                .Select(x => x.SoDuKhaDung).SingleAsync());
            Assert.Single(await context.GiaoDichVis.Where(x => x.IdVi == "topup-wallet").ToListAsync());
            Assert.Empty(await context.GiaoDichVis.Where(x => x.IdVi == secondWalletId).ToListAsync());
        }

        [Fact]
        public async Task ApproveVerifiedRequest_RepaysExistingDebtInFifoOrder()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var now = DateTime.UtcNow;
            var rentals = new[]
            {
                new PhieuThue { IdPhieuThue = "bank-rental-1", IdTaiKhoan = customer.IdTaiKhoan, IdXe = "bank-bike", IdChinhSach = "bank-policy", IdTramNhan = "bank-station", ThoiGianBatDau = now.AddDays(-2), DonGiaApDung = 30000m, TrangThai = "COMPLETED" },
                new PhieuThue { IdPhieuThue = "bank-rental-2", IdTaiKhoan = customer.IdTaiKhoan, IdXe = "bank-bike", IdChinhSach = "bank-policy", IdTramNhan = "bank-station", ThoiGianBatDau = now.AddDays(-1), DonGiaApDung = 20000m, TrangThai = "COMPLETED" }
            };
            context.PhieuThues.AddRange(rentals);
            context.KhoanNos.AddRange(
                new KhoanNo { IdKhoanNo = "bank-debt-1", IdTaiKhoan = customer.IdTaiKhoan, IdPhieuThue = rentals[0].IdPhieuThue, SoTienBanDau = 30000m, SoTienConLai = 30000m, TrangThai = "UNPAID", NgayTao = now.AddHours(-2) },
                new KhoanNo { IdKhoanNo = "bank-debt-2", IdTaiKhoan = customer.IdTaiKhoan, IdPhieuThue = rentals[1].IdPhieuThue, SoTienBanDau = 20000m, SoTienConLai = 20000m, TrangThai = "UNPAID", NgayTao = now.AddHours(-1) });
            await context.SaveChangesAsync();
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 40000m, null, null);

            await service.ApproveAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "BIDV-FIFO-REF");

            Assert.Equal(0m, (await context.KhoanNos.SingleAsync(x => x.IdKhoanNo == "bank-debt-1")).SoTienConLai);
            Assert.Equal("PAID", (await context.KhoanNos.SingleAsync(x => x.IdKhoanNo == "bank-debt-1")).TrangThai);
            Assert.Equal(10000m, (await context.KhoanNos.SingleAsync(x => x.IdKhoanNo == "bank-debt-2")).SoTienConLai);
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
        }

        [Fact]
        public async Task RejectRequest_DoesNotCreditWallet()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, null, null);

            await service.RejectAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, "Transfer not found in BIDV.");

            context.ChangeTracker.Clear();
            Assert.Equal("REJECTED", (await context.YeuCauNapTiens.SingleAsync()).TrangThai);
            Assert.Equal(admin.IdTaiKhoan, (await context.YeuCauNapTiens.SingleAsync()).IdAdminXuLy);
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task CustomerCannotApproveRequest_AndCannotApproveOwnRequest()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, null, null);

            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.ApproveAsync(request.IdYeuCauNapTien, customer.IdTaiKhoan, true, "BANK-REF"));

            customer.VaiTro = "ADMIN";
            await context.SaveChangesAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ApproveAsync(request.IdYeuCauNapTien, customer.IdTaiKhoan, true, "BANK-REF"));
            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
        }

        [Fact]
        public async Task ApprovalRequiresExplicitFundsConfirmation()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, null, null);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ApproveAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, false, "BANK-REF"));
            Assert.Equal("PENDING", (await context.YeuCauNapTiens.SingleAsync()).TrangThai);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task VerifiedCreditMethod_RejectsPendingRequest()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, null, null);

            await using (var transaction = await context.Database.BeginTransactionAsync())
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() =>
                    new TopUpService(context).CreditVerifiedTransferInCurrentTransactionAsync(
                        request.IdYeuCauNapTien, customer.IdTaiKhoan, request.SoTien));
                await transaction.RollbackAsync();
            }

            Assert.Equal(50000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task DuplicateApproval_CannotCreditWalletTwice()
        {
            using var context = CreateContextWithAccounts();
            var customer = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "CUSTOMER");
            var admin = await context.TaiKhoans.SingleAsync(x => x.VaiTro == "ADMIN");
            var service = CreateService(context);
            var request = await service.CreateAsync(customer.IdTaiKhoan, 30000m, null, null);

            await service.ApproveAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "BANK-REF-ONCE");
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                service.ApproveAsync(request.IdYeuCauNapTien, admin.IdTaiKhoan, true, "BANK-REF-ONCE"));

            Assert.Equal(80000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Single(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public async Task ConcurrentApprovals_CannotCreditTheSameRequestTwice()
        {
            var connectionString = $"Data Source=bank-approval-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
            using var keepAlive = new SqliteConnection(connectionString);
            await keepAlive.OpenAsync();
            var options = new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options;
            string requestId;
            await using (var seed = new EcoBicycleContext(options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TaiKhoans.AddRange(MakeAccount("race-customer", "race-customer@example.com", "CUSTOMER"), MakeAccount("race-admin", "race-admin@example.com", "ADMIN"));
                seed.ViDienTus.Add(new ViDienTu { IdVi = "race-wallet", IdTaiKhoan = "race-customer", SoDuKhaDung = 1000m, NgayCapNhat = DateTime.UtcNow });
                var request = new YeuCauNapTien
                {
                    IdYeuCauNapTien = "race-request", IdTaiKhoan = "race-customer", SoTien = 50000m,
                    MaChuyenKhoan = "ECO-RACE-REF", TrangThai = "PENDING", NgayTao = DateTime.UtcNow
                };
                seed.YeuCauNapTiens.Add(request);
                await seed.SaveChangesAsync();
                requestId = request.IdYeuCauNapTien;
            }

            using var startGate = new ManualResetEventSlim(false);
            async Task<bool> TryApprove()
            {
                await using var context = new EcoBicycleContext(options);
                var service = CreateService(context);
                startGate.Wait();
                try
                {
                    await service.ApproveAsync(requestId, "race-admin", true, "BIDV-RACE-REF");
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            var first = Task.Run(TryApprove);
            var second = Task.Run(TryApprove);
            startGate.Set();
            var results = await Task.WhenAll(first, second);

            Assert.Single(results, succeeded => succeeded);
            await using var verify = new EcoBicycleContext(options);
            Assert.Equal(51000m, (await verify.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Single(await verify.GiaoDichVis.Where(x => x.LoaiGiaoDich == "TOPUP").ToListAsync());
        }

        [Fact]
        public async Task ConcurrentApprovals_ForDifferentRequestsOfSameCustomer_PreserveWalletAndDebtAccounting()
        {
            var connectionString = $"Data Source=bank-wallet-race-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
            using var keepAlive = new SqliteConnection(connectionString);
            await keepAlive.OpenAsync();
            var options = new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options;
            var now = DateTime.UtcNow;
            await using (var seed = new EcoBicycleContext(options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TaiKhoans.AddRange(
                    MakeAccount("wallet-race-customer", "wallet-race-customer@example.com", "CUSTOMER"),
                    MakeAccount("wallet-race-admin", "wallet-race-admin@example.com", "ADMIN"));
                seed.ViDienTus.Add(new ViDienTu
                {
                    IdVi = "wallet-race-wallet", IdTaiKhoan = "wallet-race-customer", SoDuKhaDung = 1000m, NgayCapNhat = now
                });
                seed.TramXes.Add(new TramXe { IdTram = "wallet-race-station", TenTram = "Race Station", DiaChi = "Test", SucChua = 1, TrangThai = "ACTIVE" });
                seed.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "wallet-race-policy", DonGiaGio = 1m, NgayBatDau = now.AddDays(-1) });
                seed.XeDaps.Add(new XeDap { IdXe = "wallet-race-bike", IdTram = "wallet-race-station", MaQr = "WALLET-RACE-QR", TenXe = "Race Bike", TrangThai = "AVAILABLE" });
                var rental = new PhieuThue
                {
                    IdPhieuThue = "wallet-race-rental", IdTaiKhoan = "wallet-race-customer", IdXe = "wallet-race-bike",
                    IdChinhSach = "wallet-race-policy", IdTramNhan = "wallet-race-station", ThoiGianBatDau = now.AddDays(-1), TrangThai = "COMPLETED"
                };
                seed.PhieuThues.Add(rental);
                seed.KhoanNos.Add(new KhoanNo
                {
                    IdKhoanNo = "wallet-race-debt", IdTaiKhoan = "wallet-race-customer", IdPhieuThue = rental.IdPhieuThue,
                    SoTienBanDau = 30000m, SoTienConLai = 30000m, TrangThai = "UNPAID", NgayTao = now.AddHours(-1)
                });
                seed.YeuCauNapTiens.AddRange(
                    new YeuCauNapTien { IdYeuCauNapTien = "wallet-race-request-1", IdTaiKhoan = "wallet-race-customer", SoTien = 20000m, MaChuyenKhoan = "ECO-WALLET-RACE-1", TrangThai = "PENDING", NgayTao = now },
                    new YeuCauNapTien { IdYeuCauNapTien = "wallet-race-request-2", IdTaiKhoan = "wallet-race-customer", SoTien = 20000m, MaChuyenKhoan = "ECO-WALLET-RACE-2", TrangThai = "PENDING", NgayTao = now });
                await seed.SaveChangesAsync();
            }

            using var startGate = new ManualResetEventSlim(false);
            async Task<bool> Approve(string requestId, string reference)
            {
                await using var context = new EcoBicycleContext(options);
                var service = CreateService(context);
                startGate.Wait();
                try
                {
                    await service.ApproveAsync(requestId, "wallet-race-admin", true, reference);
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }

            var first = Task.Run(() => Approve("wallet-race-request-1", "BIDV-WALLET-RACE-1"));
            var second = Task.Run(() => Approve("wallet-race-request-2", "BIDV-WALLET-RACE-2"));
            startGate.Set();
            var outcomes = await Task.WhenAll(first, second);

            Assert.All(outcomes, success => Assert.True(success));
            await using var verify = new EcoBicycleContext(options);
            Assert.Equal(11000m, (await verify.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Equal(0m, (await verify.KhoanNos.SingleAsync()).SoTienConLai);
            Assert.Equal(30000m, await verify.ThanhToanNos.SumAsync(x => x.SoTien));
            Assert.Equal(2, await verify.GiaoDichVis.CountAsync(x => x.LoaiGiaoDich == "DEBT_PAYMENT"));
            Assert.Equal(2, await verify.GiaoDichVis.CountAsync(x => x.LoaiGiaoDich == "TOPUP"));
            Assert.All(await verify.YeuCauNapTiens.ToListAsync(), request => Assert.NotNull(request.IdGiaoDichVi));
        }

        [Fact]
        public async Task UploadRacingWithApproval_CannotAddEvidenceAfterRequestIsApproved()
        {
            var connectionString = $"Data Source=bank-evidence-race-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
            using var keepAlive = new SqliteConnection(connectionString);
            await keepAlive.OpenAsync();
            var options = new DbContextOptionsBuilder<EcoBicycleContext>().UseSqlite(connectionString).Options;
            string requestId;
            await using (var seed = new EcoBicycleContext(options))
            {
                await seed.Database.EnsureCreatedAsync();
                seed.TaiKhoans.AddRange(MakeAccount("evidence-customer", "evidence-customer@example.com", "CUSTOMER"), MakeAccount("evidence-admin", "evidence-admin@example.com", "ADMIN"));
                seed.ViDienTus.Add(new ViDienTu { IdVi = "evidence-wallet", IdTaiKhoan = "evidence-customer", SoDuKhaDung = 1000m, NgayCapNhat = DateTime.UtcNow });
                var request = new YeuCauNapTien
                {
                    IdYeuCauNapTien = "evidence-race-request", IdTaiKhoan = "evidence-customer", SoTien = 50000m,
                    MaChuyenKhoan = "ECO-EVIDENCE-RACE", TrangThai = "PENDING", NgayTao = DateTime.UtcNow
                };
                seed.YeuCauNapTiens.Add(request);
                await seed.SaveChangesAsync();
                requestId = request.IdYeuCauNapTien;
            }

            var blockingStore = new BlockingEvidenceStore();
            var uploadTask = Task.Run(async () =>
            {
                await using var uploadContext = new EcoBicycleContext(options);
                var uploadService = CreateService(uploadContext, blockingStore);
                return await Record.ExceptionAsync(() => uploadService.UploadEvidenceAsync(
                    "evidence-customer", requestId, "CUSTOMER-RACE-REF",
                    new FormFile(new MemoryStream(new byte[] { 1 }), 0, 1, "PaymentSlip", "race.png")));
            });

            await blockingStore.SaveStarted.Task;
            await using (var adminContext = new EcoBicycleContext(options))
            {
                await CreateService(adminContext).ApproveAsync(requestId, "evidence-admin", true, "BIDV-EVIDENCE-RACE");
            }
            blockingStore.AllowSave.TrySetResult();
            var uploadException = await uploadTask;

            Assert.IsType<InvalidOperationException>(uploadException);
            await using var verify = new EcoBicycleContext(options);
            var saved = await verify.YeuCauNapTiens.SingleAsync();
            Assert.Equal("APPROVED", saved.TrangThai);
            Assert.Null(saved.TenTepBienLai);
            Assert.Null(saved.MaGiaoDichKhachHang);
            Assert.Single(await verify.GiaoDichVis.Where(x => x.LoaiGiaoDich == "TOPUP").ToListAsync());
        }

        private static EcoBicycleContext CreateContextWithAccounts()
        {
            var context = TestContextFactory.CreateContext();
            context.TaiKhoans.AddRange(
                MakeAccount("topup-customer", "topup-customer@example.com", "CUSTOMER"),
                MakeAccount("topup-admin", "topup-admin@example.com", "ADMIN"));
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = "topup-wallet", IdTaiKhoan = "topup-customer", SoDuKhaDung = 50000m, NgayCapNhat = DateTime.UtcNow
            });
            context.TramXes.Add(new TramXe { IdTram = "bank-station", TenTram = "Bank Station", DiaChi = "Test", SucChua = 1, TrangThai = "ACTIVE" });
            context.ChinhSachGiaThues.Add(new ChinhSachGiaThue { IdChinhSach = "bank-policy", DonGiaGio = 30000m, NgayBatDau = DateTime.UtcNow.AddDays(-1) });
            context.XeDaps.Add(new XeDap { IdXe = "bank-bike", IdTram = "bank-station", MaQr = "BANK-QR", TenXe = "Bank Test Bike", TrangThai = "AVAILABLE" });
            context.SaveChanges();
            return context;
        }

        private static BankTransferRequestService CreateService(EcoBicycleContext context, IBankTransferEvidenceStore? evidenceStore = null) =>
            new(context, new TopUpService(context), evidenceStore ?? new FakeEvidenceStore());

        private static TaiKhoan MakeAccount(string id, string email, string role) => new()
        {
            IdTaiKhoan = id, HoTen = id, Email = email, MatKhauMaHoa = "pwd", SoDienThoai = "0123456789",
            VaiTro = role, TrangThai = "ACTIVE", NgayTao = DateTime.UtcNow
        };

        private sealed class FakeEvidenceStore : IBankTransferEvidenceStore
        {
            public Task<string> SaveAsync(IFormFile file) => Task.FromResult(Guid.NewGuid().ToString("N") + ".png");
            public Task<Stream?> OpenReadAsync(string storedFileName) => Task.FromResult<Stream?>(new MemoryStream());
            public Task DeleteAsync(string? storedFileName) => Task.CompletedTask;
            public string GetContentType(string storedFileName) => "image/png";
        }

        private sealed class CountingEvidenceStore : IBankTransferEvidenceStore
        {
            public int SaveCalls { get; private set; }

            public Task<string> SaveAsync(IFormFile file)
            {
                SaveCalls++;
                return Task.FromResult(Guid.NewGuid().ToString("N") + ".png");
            }

            public Task<Stream?> OpenReadAsync(string storedFileName) => Task.FromResult<Stream?>(null);

            public Task DeleteAsync(string? storedFileName) => Task.CompletedTask;

            public string GetContentType(string storedFileName) => "image/png";
        }

        private sealed class BlockingEvidenceStore : IBankTransferEvidenceStore
        {
            public TaskCompletionSource SaveStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource AllowSave { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public async Task<string> SaveAsync(IFormFile file)
            {
                SaveStarted.TrySetResult();
                await AllowSave.Task;
                return Guid.NewGuid().ToString("N") + ".png";
            }

            public Task<Stream?> OpenReadAsync(string storedFileName) => Task.FromResult<Stream?>(new MemoryStream());
            public Task DeleteAsync(string? storedFileName) => Task.CompletedTask;
            public string GetContentType(string storedFileName) => "image/png";
        }
    }
}
