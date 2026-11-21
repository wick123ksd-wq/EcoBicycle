using System;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Services
{
    public interface ITopUpService
    {
        /// <summary>
        /// Process a wallet top‑up. The amount is added to the customer's wallet after any outstanding debt is repaid.
        /// Returns the updated wallet entity.
        /// </summary>
        Task<ViDienTu> TopUpAsync(string taiKhoanId, decimal amount);
    }

    public class TopUpService : ITopUpService
    {
        private readonly EcoBicycleContext _context;

        public TopUpService(EcoBicycleContext context)
        {
            _context = context;
        }

        public async Task<ViDienTu> TopUpAsync(string taiKhoanId, decimal amount)
        {
            return await ProcessTopUpAsync(taiKhoanId, amount, simulated: false);
        }

        internal async Task<ViDienTu> SimulateTopUpAsync(string taiKhoanId, decimal amount)
        {
            if (amount <= 0 || decimal.Truncate(amount) != amount)
                throw new ArgumentException("Test credit must be a positive whole-VND amount.");

            return await ProcessTopUpAsync(taiKhoanId, amount, simulated: true);
        }

        private async Task<ViDienTu> ProcessTopUpAsync(string taiKhoanId, decimal amount, bool simulated)
        {
            if (amount <= 0)
                throw new ArgumentException("Top‑up amount must be positive.");

            // Load account and wallet
            var taiKhoan = await _context.TaiKhoans
                .Include(t => t.ViDienTu)
                .FirstOrDefaultAsync(t => t.IdTaiKhoan == taiKhoanId)
                ?? throw new ArgumentException("Account not found.");

            var wallet = taiKhoan.ViDienTu ?? throw new InvalidOperationException("Wallet not found.");

            // Begin transaction to ensure atomicity of debt repayment and wallet update
            using var transaction = await _context.Database.BeginTransactionAsync();

            // Repay outstanding debt first, if any
            // Repay outstanding debt first, if any
            var outstandingDebt = await _context.KhoanNos
                .Include(k => k.PhieuThue)
                .Where(k => k.PhieuThue != null && k.PhieuThue.IdTaiKhoan == taiKhoanId && k.SoTienConLai > 0)
                .OrderBy(k => k.NgayTao) // repay oldest debt first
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
            await transaction.CommitAsync();

            return wallet;
        }
    }
}
