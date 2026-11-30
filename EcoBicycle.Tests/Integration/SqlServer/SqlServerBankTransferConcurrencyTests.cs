using System.Data.Common;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.Utilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EcoBicycle.Tests.Integration.SqlServer;

public sealed class SqlServerBankTransferConcurrencyTests : IAsyncLifetime
{
    private const string TestFailureConstraint = "CK_TEST_FAIL_VERIFIED_TOPUP";
    private SqlServerTestDatabaseFixture? _database;

    public async Task InitializeAsync()
    {
        // Defensive check in addition to the custom Fact attribute: setup remains offline by default.
        if (!SqlServerFactAttribute.IsOptedIn())
            return;

        _database = new SqlServerTestDatabaseFixture();
        await _database.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        if (_database != null)
            await _database.DisposeAsync();
    }

    [SqlServerFact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ConcurrentApprovalOfSameRequest_CreditsOnce_AndReplayCannotCreditAgain()
    {
        var customerId = Guid.NewGuid().ToString();
        var adminId = Guid.NewGuid().ToString();
        var walletId = Guid.NewGuid().ToString();
        var requestId = Guid.NewGuid().ToString();
        var initialBalance = 1000m;
        const decimal amount = 50000m;
        await SeedAccountsAndWalletAsync(customerId, adminId, walletId, initialBalance);
        await SeedRequestAsync(requestId, customerId, amount, "ECD-" + Guid.NewGuid().ToString("N"));

        var attempts = await RunConcurrentPairAsync(
            context => TryApproveAsync(context, requestId, adminId, "BIDV-SQL-DUPLICATE-A-" + Guid.NewGuid().ToString("N")),
            context => TryApproveAsync(context, requestId, adminId, "BIDV-SQL-DUPLICATE-B-" + Guid.NewGuid().ToString("N")));

        var attemptsArray = new[] { attempts.First, attempts.Second };
        Assert.Single(attemptsArray, attempt => attempt.Succeeded);
        var loser = Assert.Single(attemptsArray, attempt => !attempt.Succeeded);
        Assert.IsType<InvalidOperationException>(loser.Error);
        Assert.True(
            loser.Error!.Message.Contains("pending", StringComparison.OrdinalIgnoreCase) ||
            loser.Error.Message.Contains("reviewed", StringComparison.OrdinalIgnoreCase),
            $"The losing approval failed for an unexpected reason: {loser.Error.Message}");

        await using (var verify = _database!.CreateContext())
        {
            await _database.AssertDatabaseIdentityAsync(verify);
            var request = await verify.YeuCauNapTiens.AsNoTracking().SingleAsync(x => x.IdYeuCauNapTien == requestId);
            var wallet = await verify.ViDienTus.AsNoTracking().SingleAsync(x => x.IdVi == walletId);
            var topUps = await verify.GiaoDichVis.AsNoTracking()
                .Where(x => x.IdVi == walletId && x.LoaiGiaoDich == "TOPUP")
                .ToListAsync();

            Assert.Equal("APPROVED", request.TrangThai);
            Assert.NotNull(request.IdGiaoDichVi);
            Assert.Equal(initialBalance + amount, wallet.SoDuKhaDung);
            Assert.Single(topUps);
            Assert.Equal(request.IdGiaoDichVi, topUps[0].IdGiaoDich);
            Assert.Equal(amount, topUps[0].SoTien);
        }

        await using (var replay = _database!.CreateContext())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => ApproveAsync(
                replay, requestId, adminId, "BIDV-SQL-REPLAY-" + Guid.NewGuid().ToString("N")));
        }

        await using var final = _database!.CreateContext();
        Assert.Equal(initialBalance + amount,
            (await final.ViDienTus.AsNoTracking().SingleAsync(x => x.IdVi == walletId)).SoDuKhaDung);
        Assert.Single(await final.GiaoDichVis.AsNoTracking()
            .Where(x => x.IdVi == walletId && x.LoaiGiaoDich == "TOPUP").ToListAsync());
    }

    [SqlServerFact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ConcurrentDifferentRequestsForSameCustomer_PreserveWalletAndFifoDebtAccounting()
    {
        var ids = await SeedDebtAndTwoRequestsAsync(
            initialBalance: 1000m,
            firstRequestAmount: 20000m,
            secondRequestAmount: 20000m,
            debtAmount: 30000m);

        var outcomes = await RunConcurrentPairAsync(
            context => TryApproveAsync(context, ids.FirstRequestId, ids.AdminId, "BIDV-SQL-FIFO-A-" + Guid.NewGuid().ToString("N")),
            context => TryApproveAsync(context, ids.SecondRequestId, ids.AdminId, "BIDV-SQL-FIFO-B-" + Guid.NewGuid().ToString("N")));

        Assert.True(outcomes.First.Succeeded, outcomes.First.Error?.ToString());
        Assert.True(outcomes.Second.Succeeded, outcomes.Second.Error?.ToString());

        await using var verify = _database!.CreateContext();
        await _database.AssertDatabaseIdentityAsync(verify);
        var wallet = await verify.ViDienTus.AsNoTracking().SingleAsync(x => x.IdVi == ids.WalletId);
        var debt = await verify.KhoanNos.AsNoTracking().SingleAsync(x => x.IdKhoanNo == ids.DebtId);
        var requests = await verify.YeuCauNapTiens.AsNoTracking()
            .Where(x => x.IdYeuCauNapTien == ids.FirstRequestId || x.IdYeuCauNapTien == ids.SecondRequestId)
            .ToListAsync();
        var ledger = await verify.GiaoDichVis.AsNoTracking().Where(x => x.IdVi == ids.WalletId).ToListAsync();
        var repayments = await verify.ThanhToanNos.AsNoTracking().Where(x => x.IdKhoanNo == ids.DebtId).ToListAsync();

        Assert.Equal(11000m, wallet.SoDuKhaDung);
        Assert.Equal("PAID", debt.TrangThai);
        Assert.Equal(0m, debt.SoTienConLai);
        Assert.Equal(30000m, repayments.Sum(x => x.SoTien));
        Assert.Equal(2, ledger.Count(x => x.LoaiGiaoDich == "TOPUP"));
        Assert.Equal(2, ledger.Count(x => x.LoaiGiaoDich == "DEBT_PAYMENT"));
        Assert.Equal(30000m, ledger.Where(x => x.LoaiGiaoDich == "DEBT_PAYMENT").Sum(x => -x.SoTien));
        Assert.Equal(2, requests.Count(x => x.TrangThai == "APPROVED"));
        Assert.Equal(2, requests.Select(x => x.IdGiaoDichVi).Distinct().Count());
        Assert.All(requests, request => Assert.Contains(ledger, item => item.IdGiaoDich == request.IdGiaoDichVi && item.LoaiGiaoDich == "TOPUP"));
    }

    [SqlServerFact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ConcurrentTopUpAndReturn_ProduceOrderIndependentWalletDebtAndLedgerState()
    {
        var clockTime = DateTime.UtcNow;
        var ids = await SeedReturnRaceAsync(clockTime);

        var outcomes = await RunConcurrentPairAsync(
            context => TryApproveAsync(context, ids.RequestId, ids.AdminId, "BIDV-SQL-RETURN-RACE-" + Guid.NewGuid().ToString("N")),
            async context =>
            {
                try
                {
                    var returned = await new ReturnService(context, new FixedClock(clockTime))
                        .ReturnBikeAsync(ids.ActiveRentalId, ids.CustomerId);
                    return ReturnAttempt.Success(returned.IdPhieuThue);
                }
                catch (Exception exception)
                {
                    return ReturnAttempt.Failure(exception);
                }
            });

        Assert.True(outcomes.First.Succeeded, outcomes.First.Error?.ToString());
        Assert.True(outcomes.Second.Succeeded, outcomes.Second.Error?.ToString());

        await using var verify = _database!.CreateContext();
        await _database.AssertDatabaseIdentityAsync(verify);
        var wallet = await verify.ViDienTus.AsNoTracking().SingleAsync(x => x.IdVi == ids.WalletId);
        var oldDebt = await verify.KhoanNos.AsNoTracking().SingleAsync(x => x.IdKhoanNo == ids.OldDebtId);
        var returnDebt = await verify.KhoanNos.AsNoTracking().SingleAsync(x => x.IdPhieuThue == ids.ActiveRentalId);
        var rental = await verify.PhieuThues.AsNoTracking().SingleAsync(x => x.IdPhieuThue == ids.ActiveRentalId);
        var bicycle = await verify.XeDaps.AsNoTracking().SingleAsync(x => x.IdXe == ids.ActiveBicycleId);
        var request = await verify.YeuCauNapTiens.AsNoTracking().SingleAsync(x => x.IdYeuCauNapTien == ids.RequestId);
        var ledger = await verify.GiaoDichVis.AsNoTracking().Where(x => x.IdVi == ids.WalletId).ToListAsync();
        var repayments = await verify.ThanhToanNos.AsNoTracking().Where(x => x.IdKhoanNo == ids.OldDebtId).ToListAsync();

        Assert.Equal(0m, wallet.SoDuKhaDung);
        Assert.Equal("PAID", oldDebt.TrangThai);
        Assert.Equal(0m, oldDebt.SoTienConLai);
        Assert.Equal("UNPAID", returnDebt.TrangThai);
        Assert.Equal(10000m, returnDebt.SoTienConLai);
        Assert.Equal(10000m, returnDebt.SoTienBanDau);
        Assert.Equal("COMPLETED", rental.TrangThai);
        Assert.Equal(10000m, rental.ChiPhiThucTe);
        Assert.Equal("AVAILABLE", bicycle.TrangThai);
        Assert.Equal("APPROVED", request.TrangThai);
        Assert.Equal(5000m, repayments.Sum(x => x.SoTien));
        Assert.Single(ledger.Where(x => x.LoaiGiaoDich == "TOPUP" && x.SoTien == 5000m));
        Assert.Single(ledger.Where(x => x.LoaiGiaoDich == "RETURN" && x.SoTien == -10000m));
        Assert.Single(ledger.Where(x => x.LoaiGiaoDich == "DEBT_PAYMENT" && x.SoTien == -5000m));
        Assert.Equal(request.IdGiaoDichVi,
            ledger.Single(x => x.LoaiGiaoDich == "TOPUP").IdGiaoDich);
    }

    [SqlServerFact]
    [Trait("Category", "SqlServerIntegration")]
    public async Task ApprovalFailureRollsBackClaimAndLedger_ThenRetrySucceeds()
    {
        var customerId = Guid.NewGuid().ToString();
        var adminId = Guid.NewGuid().ToString();
        var walletId = Guid.NewGuid().ToString();
        var requestId = Guid.NewGuid().ToString();
        const decimal initialBalance = 7000m;
        const decimal amount = 12000m;
        await SeedAccountsAndWalletAsync(customerId, adminId, walletId, initialBalance);
        await SeedRequestAsync(requestId, customerId, amount, "ECRB-" + Guid.NewGuid().ToString("N"));

        await using (var setup = _database!.CreateContext())
        {
            await setup.Database.ExecuteSqlRawAsync($$"""
                ALTER TABLE [dbo].[GIAO_DICH_VI]
                ADD CONSTRAINT [{{TestFailureConstraint}}] CHECK ([loai_giao_dich] <> 'TOPUP');
                """);
        }

        try
        {
            await using var failing = _database!.CreateContext();
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => ApproveAsync(
                failing, requestId, adminId, "BIDV-SQL-ROLLBACK-" + Guid.NewGuid().ToString("N")));
            Assert.Contains(TestFailureConstraint, error.ToString());
        }
        finally
        {
            await using var cleanup = _database!.CreateContext();
            await cleanup.Database.ExecuteSqlRawAsync($$"""
                ALTER TABLE [dbo].[GIAO_DICH_VI]
                DROP CONSTRAINT [{{TestFailureConstraint}}];
                """);
        }

        await using (var verifyRollback = _database!.CreateContext())
        {
            var request = await verifyRollback.YeuCauNapTiens.AsNoTracking().SingleAsync(x => x.IdYeuCauNapTien == requestId);
            var wallet = await verifyRollback.ViDienTus.AsNoTracking().SingleAsync(x => x.IdVi == walletId);
            Assert.Equal("PENDING", request.TrangThai);
            Assert.Null(request.IdAdminXuLy);
            Assert.Null(request.IdGiaoDichVi);
            Assert.Equal(initialBalance, wallet.SoDuKhaDung);
            Assert.Empty(await verifyRollback.GiaoDichVis.AsNoTracking().Where(x => x.IdVi == walletId).ToListAsync());
        }

        await using (var retry = _database!.CreateContext())
        {
            await ApproveAsync(retry, requestId, adminId, "BIDV-SQL-RETRY-" + Guid.NewGuid().ToString("N"));
        }

        await using var final = _database!.CreateContext();
        var completedRequest = await final.YeuCauNapTiens.AsNoTracking().SingleAsync(x => x.IdYeuCauNapTien == requestId);
        Assert.Equal("APPROVED", completedRequest.TrangThai);
        Assert.NotNull(completedRequest.IdGiaoDichVi);
        Assert.Equal(initialBalance + amount,
            (await final.ViDienTus.AsNoTracking().SingleAsync(x => x.IdVi == walletId)).SoDuKhaDung);
        Assert.Single(await final.GiaoDichVis.AsNoTracking()
            .Where(x => x.IdVi == walletId && x.LoaiGiaoDich == "TOPUP").ToListAsync());
    }

    private async Task<(TFirst First, TSecond Second)> RunConcurrentPairAsync<TFirst, TSecond>(
        Func<EcoBicycleContext, Task<TFirst>> firstOperation,
        Func<EcoBicycleContext, Task<TSecond>> secondOperation)
    {
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstReady = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondReady = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstTask = RunWorkerAsync(firstReady, firstOperation);
        var secondTask = RunWorkerAsync(secondReady, secondOperation);

        try
        {
            var sessions = await Task.WhenAll(firstReady.Task, secondReady.Task)
                .WaitAsync(TimeSpan.FromSeconds(20));
            Assert.NotEqual(sessions[0], sessions[1]);
            startGate.TrySetResult();
            await Task.WhenAll(firstTask, secondTask).WaitAsync(TimeSpan.FromSeconds(45));
            return (await firstTask, await secondTask);
        }
        finally
        {
            // Always release both workers if readiness/assertions/operations fail.
            startGate.TrySetResult();
            try
            {
                await Task.WhenAll(firstTask, secondTask).WaitAsync(TimeSpan.FromSeconds(45));
            }
            catch
            {
                // Preserve the primary test failure; SQL and worker waits are bounded above.
            }
        }

        async Task<TWorker> RunWorkerAsync<TWorker>(
            TaskCompletionSource<int> ready,
            Func<EcoBicycleContext, Task<TWorker>> operation)
        {
            EcoBicycleContext? context = null;
            try
            {
                context = _database!.CreateContext();
                var sessionId = await _database.OpenConnectionAndGetSessionIdAsync(context);
                ready.TrySetResult(sessionId);
                await startGate.Task.WaitAsync(TimeSpan.FromSeconds(20));
                return await operation(context);
            }
            catch (Exception exception)
            {
                ready.TrySetException(exception);
                throw;
            }
            finally
            {
                if (context != null)
                    await context.DisposeAsync();
            }
        }
    }

    private async Task SeedAccountsAndWalletAsync(string customerId, string adminId, string walletId, decimal balance)
    {
        await using var context = _database!.CreateContext();
        var now = DateTime.UtcNow;
        context.TaiKhoans.AddRange(
            MakeAccount(customerId, "sql-customer-" + Guid.NewGuid().ToString("N") + "@example.test", "CUSTOMER"),
            MakeAccount(adminId, "sql-admin-" + Guid.NewGuid().ToString("N") + "@example.test", "ADMIN"));
        context.ViDienTus.Add(new ViDienTu
        {
            IdVi = walletId,
            IdTaiKhoan = customerId,
            SoDuKhaDung = balance,
            NgayCapNhat = now
        });
        await context.SaveChangesAsync();
    }

    private async Task SeedRequestAsync(string requestId, string customerId, decimal amount, string transferReference)
    {
        await using var context = _database!.CreateContext();
        context.YeuCauNapTiens.Add(new YeuCauNapTien
        {
            IdYeuCauNapTien = requestId,
            IdTaiKhoan = customerId,
            SoTien = amount,
            MaChuyenKhoan = transferReference,
            TrangThai = "PENDING",
            NgayTao = DateTime.UtcNow
        });
        await context.SaveChangesAsync();
    }

    private async Task<DebtRequestScenario> SeedDebtAndTwoRequestsAsync(
        decimal initialBalance,
        decimal firstRequestAmount,
        decimal secondRequestAmount,
        decimal debtAmount)
    {
        var customerId = Guid.NewGuid().ToString();
        var adminId = Guid.NewGuid().ToString();
        var walletId = Guid.NewGuid().ToString();
        var rentalId = Guid.NewGuid().ToString();
        var debtId = Guid.NewGuid().ToString();
        var firstRequestId = Guid.NewGuid().ToString();
        var secondRequestId = Guid.NewGuid().ToString();
        var now = DateTime.UtcNow;

        await SeedAccountsAndWalletAsync(customerId, adminId, walletId, initialBalance);
        await SeedRentalFoundationAsync(customerId, rentalId, Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), now, "COMPLETED", 10000m);
        await using var context = _database!.CreateContext();
        context.KhoanNos.Add(new KhoanNo
        {
            IdKhoanNo = debtId,
            IdTaiKhoan = customerId,
            IdPhieuThue = rentalId,
            SoTienBanDau = debtAmount,
            SoTienConLai = debtAmount,
            TrangThai = "UNPAID",
            NgayTao = now.AddHours(-2)
        });
        context.YeuCauNapTiens.AddRange(
            MakePendingRequest(firstRequestId, customerId, firstRequestAmount, "EFA-" + Guid.NewGuid().ToString("N"), now),
            MakePendingRequest(secondRequestId, customerId, secondRequestAmount, "EFB-" + Guid.NewGuid().ToString("N"), now.AddSeconds(1)));
        await context.SaveChangesAsync();

        return new DebtRequestScenario(customerId, adminId, walletId, debtId, firstRequestId, secondRequestId);
    }

    private async Task<ReturnRaceScenario> SeedReturnRaceAsync(DateTime clockTime)
    {
        var customerId = Guid.NewGuid().ToString();
        var adminId = Guid.NewGuid().ToString();
        var walletId = Guid.NewGuid().ToString();
        var stationId = Guid.NewGuid().ToString();
        var policyId = Guid.NewGuid().ToString();
        var oldBikeId = Guid.NewGuid().ToString();
        var activeBikeId = Guid.NewGuid().ToString();
        var oldRentalId = Guid.NewGuid().ToString();
        var activeRentalId = Guid.NewGuid().ToString();
        var oldDebtId = Guid.NewGuid().ToString();
        var requestId = Guid.NewGuid().ToString();
        var transferReference = "ECR-" + Guid.NewGuid().ToString("N");

        await SeedAccountsAndWalletAsync(customerId, adminId, walletId, 0m);
        await using var context = _database!.CreateContext();
        context.TramXes.Add(new TramXe
        {
            IdTram = stationId,
            TenTram = "SQL concurrency test station",
            DiaChi = "Test-only LocalDB data",
            SucChua = 2,
            TrangThai = "ACTIVE"
        });
        context.ChinhSachGiaThues.Add(new ChinhSachGiaThue
        {
            IdChinhSach = policyId,
            DonGiaGio = 5000m,
            NgayBatDau = clockTime.AddDays(-10)
        });
        context.XeDaps.AddRange(
            new XeDap { IdXe = oldBikeId, IdTram = stationId, MaQr = "SQL-OLD-" + Guid.NewGuid().ToString("N"), TenXe = "Old test bicycle", TrangThai = "AVAILABLE" },
            new XeDap { IdXe = activeBikeId, IdTram = stationId, MaQr = "SQL-ACTIVE-" + Guid.NewGuid().ToString("N"), TenXe = "Active test bicycle", TrangThai = "RENTED" });
        context.PhieuThues.AddRange(
            MakeRental(oldRentalId, customerId, oldBikeId, policyId, stationId, clockTime.AddDays(-3), 5000m, "COMPLETED"),
            MakeRental(activeRentalId, customerId, activeBikeId, policyId, stationId, clockTime.AddMinutes(-90), 5000m, "ACTIVE"));
        context.KhoanNos.Add(new KhoanNo
        {
            IdKhoanNo = oldDebtId,
            IdTaiKhoan = customerId,
            IdPhieuThue = oldRentalId,
            SoTienBanDau = 5000m,
            SoTienConLai = 5000m,
            TrangThai = "UNPAID",
            NgayTao = clockTime.AddDays(-2)
        });
        context.YeuCauNapTiens.Add(MakePendingRequest(
            requestId, customerId, 5000m, transferReference, clockTime.AddMinutes(-1)));
        await context.SaveChangesAsync();

        return new ReturnRaceScenario(
            customerId, adminId, walletId, oldDebtId, requestId, activeRentalId, activeBikeId);
    }

    private async Task SeedRentalFoundationAsync(
        string customerId,
        string rentalId,
        string bikeId,
        string stationId,
        DateTime now,
        string rentalStatus,
        decimal hourlyPrice)
    {
        await using var context = _database!.CreateContext();
        var policyId = Guid.NewGuid().ToString();
        context.TramXes.Add(new TramXe
        {
            IdTram = stationId,
            TenTram = "SQL concurrency debt station",
            DiaChi = "Test-only LocalDB data",
            SucChua = 1,
            TrangThai = "ACTIVE"
        });
        context.ChinhSachGiaThues.Add(new ChinhSachGiaThue
        {
            IdChinhSach = policyId,
            DonGiaGio = hourlyPrice,
            NgayBatDau = now.AddDays(-1)
        });
        context.XeDaps.Add(new XeDap
        {
            IdXe = bikeId,
            IdTram = stationId,
            MaQr = "SQL-DEBT-" + Guid.NewGuid().ToString("N"),
            TenXe = "SQL debt test bicycle",
            TrangThai = "AVAILABLE"
        });
        context.PhieuThues.Add(MakeRental(
            rentalId, customerId, bikeId, policyId, stationId, now.AddDays(-2), hourlyPrice, rentalStatus));
        await context.SaveChangesAsync();
    }

    private static async Task<ApprovalAttempt> TryApproveAsync(
        EcoBicycleContext context,
        string requestId,
        string adminId,
        string bankReference)
    {
        try
        {
            await ApproveAsync(context, requestId, adminId, bankReference);
            return ApprovalAttempt.Success();
        }
        catch (Exception exception)
        {
            return ApprovalAttempt.Failure(exception);
        }
    }

    private static Task ApproveAsync(EcoBicycleContext context, string requestId, string adminId, string bankReference) =>
        CreateRequestService(context).ApproveAsync(requestId, adminId, true, bankReference);

    private static BankTransferRequestService CreateRequestService(EcoBicycleContext context) =>
        new(context, new TopUpService(context), NullEvidenceStore.Instance);

    private static TaiKhoan MakeAccount(string id, string email, string role) => new()
    {
        IdTaiKhoan = id,
        HoTen = role + " SQL integration test",
        Email = email,
        MatKhauMaHoa = "test-only-not-a-real-password",
        SoDienThoai = "0123456789",
        VaiTro = role,
        TrangThai = "ACTIVE",
        NgayTao = DateTime.UtcNow
    };

    private static YeuCauNapTien MakePendingRequest(
        string id,
        string customerId,
        decimal amount,
        string transferReference,
        DateTime createdAt) => new()
    {
        IdYeuCauNapTien = id,
        IdTaiKhoan = customerId,
        SoTien = amount,
        MaChuyenKhoan = transferReference,
        TrangThai = "PENDING",
        NgayTao = createdAt
    };

    private static PhieuThue MakeRental(
        string id,
        string customerId,
        string bikeId,
        string policyId,
        string stationId,
        DateTime startTime,
        decimal hourlyPrice,
        string status) => new()
    {
        IdPhieuThue = id,
        IdTaiKhoan = customerId,
        IdXe = bikeId,
        IdChinhSach = policyId,
        IdTramNhan = stationId,
        ThoiGianBatDau = startTime,
        DonGiaApDung = hourlyPrice,
        TrangThai = status
    };

    private sealed record DebtRequestScenario(
        string CustomerId,
        string AdminId,
        string WalletId,
        string DebtId,
        string FirstRequestId,
        string SecondRequestId);

    private sealed record ReturnRaceScenario(
        string CustomerId,
        string AdminId,
        string WalletId,
        string OldDebtId,
        string RequestId,
        string ActiveRentalId,
        string ActiveBicycleId);

    private sealed record ApprovalAttempt(bool Succeeded, Exception? Error)
    {
        public static ApprovalAttempt Success() => new(true, null);
        public static ApprovalAttempt Failure(Exception error) => new(false, error);
    }

    private sealed record ReturnAttempt(bool Succeeded, string? RentalId, Exception? Error)
    {
        public static ReturnAttempt Success(string rentalId) => new(true, rentalId, null);
        public static ReturnAttempt Failure(Exception error) => new(false, null, error);
    }

    private sealed class FixedClock(DateTime utcNow) : IClock
    {
        public DateTime UtcNow { get; } = utcNow;
    }

    private sealed class NullEvidenceStore : IBankTransferEvidenceStore
    {
        public static NullEvidenceStore Instance { get; } = new();

        public Task<string> SaveAsync(Microsoft.AspNetCore.Http.IFormFile file) =>
            throw new NotSupportedException("Evidence is not used in SQL Server concurrency tests.");

        public Task<Stream?> OpenReadAsync(string storedFileName) => Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string? storedFileName) => Task.CompletedTask;

        public string GetContentType(string storedFileName) => "application/octet-stream";
    }
}
