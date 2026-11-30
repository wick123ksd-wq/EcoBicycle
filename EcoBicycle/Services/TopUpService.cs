using System;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace EcoBicycle.Services
{
    public interface ITopUpService
    {
        /// <summary>
        /// Process a wallet top‑up. The amount is added to the customer's wallet after any outstanding debt is repaid.
        /// Returns the updated wallet entity.
        /// </summary>
        Task<ViDienTu> TopUpAsync(string taiKhoanId, decimal amount);
        Task<VerifiedTopUpResult> CreditVerifiedTransferInCurrentTransactionAsync(string requestId, string taiKhoanId, decimal amount);
    }

    public sealed record VerifiedTopUpResult(ViDienTu Wallet, string LedgerTransactionId);

    public class TopUpService : ITopUpService
    {
        private readonly EcoBicycleContext _context;

        public TopUpService(EcoBicycleContext context)
        {
            _context = context;
        }

        public async Task<ViDienTu> TopUpAsync(string taiKhoanId, decimal amount)
        {
            return (await ProcessTopUpAsync(taiKhoanId, amount, simulated: false, ownTransaction: true)).Wallet;
        }

        public async Task<VerifiedTopUpResult> CreditVerifiedTransferInCurrentTransactionAsync(string requestId, string taiKhoanId, decimal amount)
        {
            if (_context.Database.CurrentTransaction == null)
                throw new InvalidOperationException("Verified transfer credit requires an existing approval transaction.");

            var approvedRequestExists = await _context.YeuCauNapTiens.AnyAsync(r =>
                r.IdYeuCauNapTien == requestId &&
                r.IdTaiKhoan == taiKhoanId &&
                r.SoTien == amount &&
                r.TrangThai == "APPROVED" &&
                r.IdAdminXuLy != null &&
                r.NgayXuLy != null &&
                r.MaGiaoDichXacNhan != null &&
                r.IdGiaoDichVi == null);
            if (!approvedRequestExists)
                throw new InvalidOperationException("Wallet credit requires an approved and verified bank transfer request.");

            var result = await ProcessTopUpAsync(taiKhoanId, amount, simulated: false, ownTransaction: false);
            var linked = await _context.YeuCauNapTiens
                .Where(r => r.IdYeuCauNapTien == requestId && r.TrangThai == "APPROVED" && r.IdGiaoDichVi == null)
                .ExecuteUpdateAsync(update => update.SetProperty(r => r.IdGiaoDichVi, result.LedgerTransactionId));
            if (linked != 1)
                throw new InvalidOperationException("The wallet ledger transaction could not be linked to its approved request.");

            return result;
        }

        internal async Task<ViDienTu> SimulateTopUpAsync(string taiKhoanId, decimal amount)
        {
            if (amount <= 0 || decimal.Truncate(amount) != amount)
                throw new ArgumentException("Test credit must be a positive whole-VND amount.");

            return (await ProcessTopUpAsync(taiKhoanId, amount, simulated: true, ownTransaction: true)).Wallet;
        }

        private async Task<VerifiedTopUpResult> ProcessTopUpAsync(string taiKhoanId, decimal amount, bool simulated, bool ownTransaction)
        {
            if (amount <= 0)
                throw new ArgumentException("Top‑up amount must be positive.");

            // SQLite tests use a process-local lock; production SQL Server uses sp_getapplock.
            // Keep either lock until the complete transaction has committed.
            using var localLock = ownTransaction
                ? await WalletAccountSerialization.AcquireLocalAsync(_context, taiKhoanId)
                : null;
            IDbContextTransaction? transaction = null;
            if (ownTransaction)
                transaction = await _context.Database.BeginTransactionAsync();
            else if (_context.Database.CurrentTransaction == null)
                throw new InvalidOperationException("A surrounding transaction is required.");

            try
            {
            if (ownTransaction)
                await WalletAccountSerialization.AcquireSqlServerAsync(_context, taiKhoanId);

            // Read wallet and debt only after acquiring the customer-scoped lock.
            var taiKhoan = await _context.TaiKhoans
                .Include(t => t.ViDienTu)
                .FirstOrDefaultAsync(t => t.IdTaiKhoan == taiKhoanId)
                ?? throw new ArgumentException("Account not found.");

            var wallet = taiKhoan.ViDienTu ?? throw new InvalidOperationException("Wallet not found.");

            // Repay outstanding debt first, if any
            var outstandingDebt = await _context.KhoanNos
                .Include(k => k.PhieuThue)
                .Where(k => k.PhieuThue != null && k.PhieuThue.IdTaiKhoan == taiKhoanId && k.SoTienConLai > 0)
                .OrderBy(k => k.NgayTao)
                .ThenBy(k => k.IdKhoanNo) // stable ordering when creation times tie
                .ToListAsync();

            decimal remainingAmount = amount;
            foreach (var debt in outstandingDebt)
            {
                if (remainingAmount <= 0)
                    break;

                decimal repaymentAmount = 0m;
                if (remainingAmount >= debt.SoTienConLai)
                {
                    // Fully repay this debt
                    repaymentAmount = debt.SoTienConLai;
                    remainingAmount -= debt.SoTienConLai;
                    debt.SoTienConLai = 0;
                    debt.TrangThai = "PAID";
                }
                else
                {
                    // Partial repayment
                    repaymentAmount = remainingAmount;
                    debt.SoTienConLai -= remainingAmount;
                    remainingAmount = 0;
                    // Keep existing status
                }

                // Update debt record
                _context.KhoanNos.Update(debt);

                // Record DEBT_PAYMENT transaction (negative amount)
                var debtTx = new GiaoDichVi
                {
                    IdGiaoDich = Guid.NewGuid().ToString(),
                    IdVi = wallet.IdVi,
                    IdPhieuThue = debt.IdPhieuThue,
                    SoTien = -repaymentAmount,
                    ThoiGianTao = DateTime.UtcNow,
                    LoaiGiaoDich = "DEBT_PAYMENT",
                    TrangThai = simulated ? "SIMULATED" : "COMPLETED"
                };
                await _context.GiaoDichVis.AddAsync(debtTx);

                // Create corresponding ThanhToanNo linking payment to debt
                var thanhToan = new ThanhToanNo
                {
                    IdThanhToanNo = Guid.NewGuid().ToString(),
                    IdKhoanNo = debt.IdKhoanNo,
                    IdGiaoDich = debtTx.IdGiaoDich,
                    SoTien = repaymentAmount,
                    ThoiGianThanhToan = DateTime.UtcNow
                };
                await _context.AddAsync(thanhToan);
            }

            // Add any leftover to wallet balance
            if (remainingAmount > 0)
                wallet.SoDuKhaDung += remainingAmount;

            // Record wallet transaction (positive amount)
            var giaoDich = new GiaoDichVi
            {
                IdGiaoDich = Guid.NewGuid().ToString(),
                IdVi = wallet.IdVi,
                IdPhieuThue = null,
                SoTien = amount, // record full incoming amount
                ThoiGianTao = DateTime.UtcNow,
                LoaiGiaoDich = simulated ? "TEST_CREDIT" : "TOPUP",
                TrangThai = simulated ? "SIMULATED" : "COMPLETED"
            };
            await _context.GiaoDichVis.AddAsync(giaoDich);

            _context.ViDienTus.Update(wallet);
            await _context.SaveChangesAsync();
            if (transaction != null)
                await transaction.CommitAsync();

            return new VerifiedTopUpResult(wallet, giaoDich.IdGiaoDich);
            }
            catch
            {
                if (transaction != null)
                    await transaction.RollbackAsync();
                throw;
            }
            finally
            {
                if (transaction != null)
                    await transaction.DisposeAsync();
            }
        }
    }
}
