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
        Task<PhieuThue> ReturnBikeAsync(string rentalId);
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

        public async Task<PhieuThue> ReturnBikeAsync(string rentalId)
        {
            // Load active rental
            var rental = await _context.PhieuThus
                .Include(p => p.XeDap)
                .Include(p => p.TaiKhoan)
                    .ThenInclude(t => t.ViDienTu)
                .FirstOrDefaultAsync(p => p.IdPhieuThue == rentalId);

            if (rental == null)
                throw new ArgumentException("Rental record not found.");

            if (!rental.TrangThai.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Rental has already been processed.");

            // Determine applicable pricing policy (take first policy for simplicity)
            var policy = await _context.ChinhSachGiaThues.FirstOrDefaultAsync();
            if (policy == null)
                throw new InvalidOperationException("Pricing policy not configured.");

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
            decimal remainingDebt = 0m;

            if (wallet.SoDuKhaDung >= cost)
            {
                wallet.SoDuKhaDung -= cost;
            }
            else
            {
                remainingDebt = cost - wallet.SoDuKhaDung;
                wallet.SoDuKhaDung = 0;
            }

            // Record debt if needed
            if (remainingDebt > 0)
            {
                var debt = new KhoanNo
                {
                    IdKhoanNo = Guid.NewGuid().ToString(),
                    IdPhieuThue = rental.IdPhieuThue,
                    SoTienBanDau = remainingDebt,
                    SoTienConLai = remainingDebt,
                    TrangThai = "UNPAID",
                    NgayTao = _clock.UtcNow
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
                ThoiGianTao = _clock.UtcNow,
                LoaiGiaoDich = "RETURN",
                TrangThai = "COMPLETED"
            };
            await _context.GiaoDichVis.AddAsync(giaoDich);

            // Update rental record
            rental.ThoiGianKetThuc = returnTime;
            rental.ChiPhiThucTe = cost;
            rental.TrangThai = "COMPLETED";

            // Update bicycle status
            var bike = rental.XeDap ?? await _context.XeDaps.FirstOrDefaultAsync(x => x.IdXe == rental.IdXe);
            if (bike != null)
                bike.TrangThai = "AVAILABLE";

            // Save all changes in a transaction
            await using var tx = await _context.Database.BeginTransactionAsync();
            _context.PhieuThus.Update(rental);
            if (bike != null) _context.XeDaps.Update(bike);
            _context.ViDienTus.Update(wallet);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            return rental;
        }
    }
}
