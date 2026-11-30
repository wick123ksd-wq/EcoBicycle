using System;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Utilities;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Services
{
    public interface IReturnService
    {
        Task<PhieuThue> ReturnBikeAsync(string rentalId, string authenticatedCustomerId);
    }

    public class ReturnService : IReturnService
    {
        private readonly EcoBicycleContext _context;
        private readonly IClock _clock;
        private const decimal MinimumBalance = 0m; // No deposit logic

        public ReturnService(EcoBicycleContext context, IClock clock)
        {
            _context = context;
            _clock = clock;
        }

        public async Task<PhieuThue> ReturnBikeAsync(string rentalId, string authenticatedCustomerId)
        {
            // Acquire the same per-customer lock used by top-ups before reading wallet state.
            using var localLock = await WalletAccountSerialization.AcquireLocalAsync(_context, authenticatedCustomerId);
            // Keep the compare-and-set and all financial updates in one transaction.
            await using var tx = await _context.Database.BeginTransactionAsync();
            await WalletAccountSerialization.AcquireSqlServerAsync(_context, authenticatedCustomerId);

            // Restrict lookup to the authenticated customer's own rental.
            var rental = await _context.PhieuThus
                .Include(p => p.XeDap)
                .Include(p => p.TaiKhoan)
                    .ThenInclude(t => t.ViDienTu)
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.IdPhieuThue == rentalId && p.IdTaiKhoan == authenticatedCustomerId);

            if (rental == null)
                throw new ArgumentException("Rental record not found.");

            if (!rental.TrangThai.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Rental has already been processed.");

            // Determine start and return times
            var startTime = rental.ThoiGianBatDau;
            var returnTime = _clock.UtcNow;

            if (startTime == default(DateTime))
                throw new InvalidOperationException("Rental start time is missing.");
            // Calculate elapsed hours, rounding up any fractional part
            var elapsed = returnTime - startTime;
            int totalHours;
            if (elapsed <= TimeSpan.Zero)
                throw new InvalidOperationException("Invalid rental duration.");

            totalHours = (int)((elapsed.Ticks + TimeSpan.TicksPerHour - 1) / TimeSpan.TicksPerHour);

            // Compute cost using historical price snapshot
            var cost = (decimal)totalHours * rental.DonGiaApDung;

            // Process wallet & debt
            var wallet = rental.TaiKhoan.ViDienTu ?? throw new InvalidOperationException("Wallet not found.");
            var balanceBeforeReturn = wallet.SoDuKhaDung;
            decimal balanceAfterReturn;
            decimal remainingDebt = 0m;

            if (balanceBeforeReturn >= cost)
            {
                balanceAfterReturn = balanceBeforeReturn - cost;
            }
            else
            {
                remainingDebt = cost - balanceBeforeReturn;
                balanceAfterReturn = 0m;
            }

            // Atomically claim this active rental before adding any financial records.
            // A concurrent request can update only one row; a loser rolls back before charging.
            var claimed = await _context.PhieuThues
                .Where(p => p.IdPhieuThue == rentalId &&
                            p.IdTaiKhoan == authenticatedCustomerId &&
                            p.TrangThai == rental.TrangThai)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(p => p.TrangThai, "COMPLETED")
                    .SetProperty(p => p.ThoiGianKetThuc, returnTime)
                    .SetProperty(p => p.ChiPhiThucTe, cost));

            if (claimed != 1)
                throw new InvalidOperationException("Rental has already been processed.");

            rental.TrangThai = "COMPLETED";
            rental.ThoiGianKetThuc = returnTime;
            rental.ChiPhiThucTe = cost;

            // Record debt if needed
            if (remainingDebt > 0)
            {
                var debt = new KhoanNo
                {
                    IdKhoanNo = Guid.NewGuid().ToString(),
                    IdTaiKhoan = rental.IdTaiKhoan,
                    IdPhieuThue = rental.IdPhieuThue,
                    SoTienBanDau = remainingDebt,
                    SoTienConLai = remainingDebt,
                    TrangThai = "UNPAID",
                    NgayTao = returnTime
                };
                await _context.KhoanNos.AddAsync(debt);
            }

            // Record wallet transaction (GiaoDichVi)
            var giaoDich = new GiaoDichVi
            {
                IdGiaoDich = Guid.NewGuid().ToString(),
                IdVi = wallet.IdVi,
                IdPhieuThue = rental.IdPhieuThue,
                SoTien = -cost, // negative indicates charge
                ThoiGianTao = returnTime,
                LoaiGiaoDich = "RETURN",
                TrangThai = "COMPLETED"
            };
            await _context.GiaoDichVis.AddAsync(giaoDich);

            // Update bicycle status without attaching the detached navigation graph.
            var bike = rental.XeDap ?? await _context.XeDaps.FirstOrDefaultAsync(x => x.IdXe == rental.IdXe);
            if (bike == null)
                throw new InvalidOperationException("Bicycle not found for this rental.");
            var updatedBikes = await _context.XeDaps
                .Where(x => x.IdXe == rental.IdXe && x.TrangThai == "RENTED")
                .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.TrangThai, "AVAILABLE"));
            if (updatedBikes == 1)
            {
                bike.TrangThai = "AVAILABLE";
            }
            else
            {
                var currentBikeStatus = await _context.XeDaps.AsNoTracking()
                    .Where(x => x.IdXe == rental.IdXe)
                    .Select(x => x.TrangThai)
                    .FirstOrDefaultAsync();
                if (currentBikeStatus != "BROKEN" && currentBikeStatus != "SUSPENDED")
                    throw new InvalidOperationException("Bicycle could not be safely transitioned during return.");

                // Preserve a maintenance status rather than overwriting it when returning.
                bike.TrangThai = currentBikeStatus;
            }
            var trackedBike = _context.XeDaps.Local.FirstOrDefault(x => x.IdXe == rental.IdXe);
            if (trackedBike != null)
                trackedBike.TrangThai = bike.TrangThai;

            // Apply the wallet change only if no concurrent operation changed the balance.
            var updatedWallets = await _context.ViDienTus
                .Where(v => v.IdVi == wallet.IdVi && v.SoDuKhaDung == balanceBeforeReturn)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(v => v.SoDuKhaDung, balanceAfterReturn)
                    .SetProperty(v => v.NgayCapNhat, returnTime));
            if (updatedWallets != 1)
                throw new InvalidOperationException("Wallet balance changed while processing this return.");
            wallet.SoDuKhaDung = balanceAfterReturn;
            wallet.NgayCapNhat = returnTime;
            var trackedWallet = _context.ViDienTus.Local.FirstOrDefault(v => v.IdVi == wallet.IdVi);
            if (trackedWallet != null)
            {
                trackedWallet.SoDuKhaDung = balanceAfterReturn;
                trackedWallet.NgayCapNhat = returnTime;
            }

            // Save the wallet, bicycle, debt, and transaction in the same transaction
            // as the conditional rental state transition.
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return rental;
        }
    }
}
