using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Services
{
    public interface IRentalService
    {
        Task<PhieuThue> RentBikeAsync(string taiKhoanId, string xeDapId);
    }

    public class RentalService : IRentalService
    {
        private readonly EcoBicycleContext _context;
        private const decimal MinimumBalance = 50000m; // VND

        public RentalService(EcoBicycleContext context)
        {
            _context = context;
        }

        public async Task<PhieuThue> RentBikeAsync(string taiKhoanId, string xeDapId)
        {
            // Validate account
            var taiKhoan = await _context.TaiKhoans
                .Include(t => t.ViDienTu)
                .FirstOrDefaultAsync(t => t.IdTaiKhoan == taiKhoanId)
                ?? throw new ArgumentException("Account not found.");

            if (!taiKhoan.TrangThai.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Account is not active.");

            // No outstanding debt
            // No outstanding debt: consider any debt with remaining amount > 0
            var hasDebt = await _context.KhoanNos
                .AnyAsync(k => k.PhieuThue.IdTaiKhoan == taiKhoanId && k.SoTienConLai > 0);
            if (hasDebt)
                throw new InvalidOperationException("Account has outstanding debt.");

            // Sufficient wallet balance
            var vi = taiKhoan.ViDienTu ?? throw new InvalidOperationException("Wallet not found.");
            if (vi.SoDuKhaDung < MinimumBalance)
                throw new InvalidOperationException($"Wallet balance must be at least {MinimumBalance} VND.");

            // Bicycle availability
            var xe = await _context.XeDaps.FirstOrDefaultAsync(x => x.IdXe == xeDapId)
                ?? throw new ArgumentException("Bicycle not found.");
            if (!xe.TrangThai.Equals("AVAILABLE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Bicycle is not available for rent.");

            // Prevent multiple active rentals for same customer (if any active rental exists)
            var activeRental = await _context.PhieuThus
                .AnyAsync(p => p.IdTaiKhoan == taiKhoanId && p.TrangThai == "ACTIVE");
            if (activeRental)
                throw new InvalidOperationException("Customer already has an active rental.");

                // Select the pricing policy effective when this rental starts.
                var rentalStartTime = DateTime.UtcNow;
                var validPolicies = await _context.ChinhSachGiaThues
                    .Where(p => p.NgayBatDau <= rentalStartTime &&
                                (p.NgayKetThuc == null || p.NgayKetThuc >= rentalStartTime))
                    .Take(2)
                    .ToListAsync();

                if (validPolicies.Count == 0)
                    throw new InvalidOperationException("No pricing policy is effective at the rental start time.");
                if (validPolicies.Count > 1)
                    throw new InvalidOperationException("Multiple pricing policies are effective at the rental start time.");

                var policy = validPolicies[0];

                // Create rental record
                var phieuThue = new PhieuThue
                {
                    IdPhieuThue = Guid.NewGuid().ToString(),
                    IdTaiKhoan = taiKhoanId,
                    IdXe = xeDapId,
                    IdChinhSach = policy.IdChinhSach,
                    DonGiaApDung = policy.DonGiaGio,
                    IdTramNhan = xe.IdTram, // current station stored in XeDap
                    ThoiGianBatDau = rentalStartTime,
                    TrangThai = "ACTIVE",
                };

                // Update bicycle status
                xe.TrangThai = "RENTED";

                // Save changes within a transaction
                await using var tx = await _context.Database.BeginTransactionAsync();
                await _context.PhieuThus.AddAsync(phieuThue);
                _context.XeDaps.Update(xe);
                await _context.SaveChangesAsync();
                await tx.CommitAsync();

                return phieuThue;
        }
    }
}
