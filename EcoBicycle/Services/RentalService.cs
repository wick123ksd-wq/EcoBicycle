using System;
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
        Task<PhieuThue> RentBikeByQrAsync(string taiKhoanId, string qrToken);
        Task<RentalBikeQrInfo?> GetBikeByQrAsync(string qrToken);
    }

    public sealed class RentalBikeQrInfo
    {
        public string BikeName { get; init; } = string.Empty;
        public string StationName { get; init; } = string.Empty;
        public string BikeStatus { get; init; } = string.Empty;
        public string StationStatus { get; init; } = string.Empty;
        public decimal? CurrentHourlyPrice { get; init; }
    }

    public class RentalService : IRentalService
    {
        private readonly EcoBicycleContext _context;
        private const decimal MinimumBalance = 50000m; // VND

        public RentalService(EcoBicycleContext context)
        {
            _context = context;
        }

        public async Task<RentalBikeQrInfo?> GetBikeByQrAsync(string qrToken)
        {
            if (string.IsNullOrWhiteSpace(qrToken))
                return null;

            var bike = await _context.XeDaps.AsNoTracking()
                .Where(x => x.MaQr == qrToken)
                .Select(x => new RentalBikeQrInfo
                {
                    BikeName = x.TenXe,
                    StationName = x.TramXe.TenTram,
                    BikeStatus = x.TrangThai,
                    StationStatus = x.TramXe.TrangThai
                })
                .FirstOrDefaultAsync();
            if (bike == null)
                return null;

            // Display-only preview. RentBikeCoreAsync remains authoritative and
            // revalidates the effective policy when the customer submits the POST.
            var previewTime = DateTime.UtcNow;
            var policies = await _context.ChinhSachGiaThues.AsNoTracking()
                .Where(p => p.NgayBatDau <= previewTime &&
                            (p.NgayKetThuc == null || p.NgayKetThuc >= previewTime))
                .Take(2)
                .Select(p => p.DonGiaGio)
                .ToListAsync();

            return new RentalBikeQrInfo
            {
                BikeName = bike.BikeName,
                StationName = bike.StationName,
                BikeStatus = bike.BikeStatus,
                StationStatus = bike.StationStatus,
                CurrentHourlyPrice = policies.Count == 1 ? policies[0] : null
            };
        }

        public Task<PhieuThue> RentBikeAsync(string taiKhoanId, string xeDapId) =>
            RentBikeCoreAsync(taiKhoanId, xeDapId, null);

        public async Task<PhieuThue> RentBikeByQrAsync(string taiKhoanId, string qrToken)
        {
            if (string.IsNullOrWhiteSpace(qrToken))
                throw new ArgumentException("QR token is required.", nameof(qrToken));

            var bikeId = await _context.XeDaps.AsNoTracking()
                .Where(x => x.MaQr == qrToken)
                .Select(x => x.IdXe)
                .FirstOrDefaultAsync();

            if (bikeId == null)
                throw new ArgumentException("Bicycle QR token was not found.", nameof(qrToken));

            return await RentBikeCoreAsync(taiKhoanId, bikeId, qrToken);
        }

        private async Task<PhieuThue> RentBikeCoreAsync(string taiKhoanId, string xeDapId, string? qrToken)
        {
            // Serialize rental eligibility with returns and top-ups for this customer.
            // Keep the same ordering: local lock, transaction, then SQL Server app lock.
            using var localLock = await WalletAccountSerialization.AcquireLocalAsync(_context, taiKhoanId);
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await WalletAccountSerialization.AcquireSqlServerAsync(_context, taiKhoanId);

            var taiKhoan = await _context.TaiKhoans
                .Include(t => t.ViDienTu)
                .FirstOrDefaultAsync(t => t.IdTaiKhoan == taiKhoanId)
                ?? throw new ArgumentException("Account not found.");

            if (!taiKhoan.TrangThai.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Account is not active.");

            var hasDebt = await _context.KhoanNos
                .AnyAsync(k => k.PhieuThue.IdTaiKhoan == taiKhoanId && k.SoTienConLai > 0);
            if (hasDebt)
                throw new InvalidOperationException("Account has outstanding debt.");

            var vi = taiKhoan.ViDienTu ?? throw new InvalidOperationException("Wallet not found.");
            if (vi.SoDuKhaDung < MinimumBalance)
                throw new InvalidOperationException($"Wallet balance must be at least {MinimumBalance} VND.");

            var xe = await _context.XeDaps.AsNoTracking()
                .Include(x => x.TramXe)
                .FirstOrDefaultAsync(x => x.IdXe == xeDapId && (qrToken == null || x.MaQr == qrToken))
                ?? throw new ArgumentException("Bicycle not found.");

            if (!xe.TrangThai.Equals("AVAILABLE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Bicycle is not available for rent.");
            if (!xe.TramXe.TrangThai.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Bicycle station is not active.");

            var activeRental = await _context.PhieuThus
                .AnyAsync(p => p.IdTaiKhoan == taiKhoanId && p.TrangThai == "ACTIVE");
            if (activeRental)
                throw new InvalidOperationException("Customer already has an active rental.");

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

            var rental = new PhieuThue
            {
                IdPhieuThue = Guid.NewGuid().ToString(),
                IdTaiKhoan = taiKhoanId,
                IdXe = xeDapId,
                IdChinhSach = validPolicies[0].IdChinhSach,
                DonGiaApDung = validPolicies[0].DonGiaGio,
                IdTramNhan = xe.IdTram,
                ThoiGianBatDau = rentalStartTime,
                TrangThai = "ACTIVE"
            };

            // The conditional UPDATE is the atomic bicycle claim. Only one request can
            // transition an AVAILABLE bicycle while its station remains active. The
            // customer lock and transaction also cover the eligibility checks above.
            var claim = _context.XeDaps.Where(x =>
                x.IdXe == xeDapId &&
                x.TrangThai == "AVAILABLE" &&
                x.TramXe.TrangThai == "ACTIVE");
            if (qrToken != null)
                claim = claim.Where(x => x.MaQr == qrToken);

            var claimedCount = await claim.ExecuteUpdateAsync(update =>
                update.SetProperty(x => x.TrangThai, "RENTED"));
            if (claimedCount != 1)
                throw new InvalidOperationException("Bicycle is no longer available for rent.");

            var trackedBike = _context.XeDaps.Local.FirstOrDefault(x => x.IdXe == xeDapId);
            if (trackedBike != null)
            {
                var status = _context.Entry(trackedBike).Property(x => x.TrangThai);
                status.CurrentValue = "RENTED";
                status.OriginalValue = "RENTED";
                status.IsModified = false;
            }

            await _context.PhieuThus.AddAsync(rental);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return rental;
        }
    }
}
