using System;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Services
{
    public sealed class BankTransferRequestService : IBankTransferRequestService
    {
        private readonly EcoBicycleContext _context;
        private readonly ITopUpService _topUpService;
        private readonly IBankTransferEvidenceStore _evidenceStore;

        public BankTransferRequestService(
            EcoBicycleContext context,
            ITopUpService topUpService,
            IBankTransferEvidenceStore evidenceStore)
        {
            _context = context;
            _topUpService = topUpService;
            _evidenceStore = evidenceStore;
        }

        public async Task<YeuCauNapTien> CreateAsync(
            string customerId,
            decimal amount,
            string? customerBankReference,
            IFormFile? paymentSlip)
        {
            ValidateAmount(amount);
            ValidateOptionalReference(customerBankReference);
            await EnsureAccountRoleAsync(customerId, "CUSTOMER");
            if (!await _context.ViDienTus.AnyAsync(v => v.IdTaiKhoan == customerId))
                throw new InvalidOperationException("Customer wallet was not found.");

            var storedFileName = paymentSlip == null ? null : await _evidenceStore.SaveAsync(paymentSlip);
            var request = new YeuCauNapTien
            {
                IdYeuCauNapTien = Guid.NewGuid().ToString(),
                IdTaiKhoan = customerId,
                SoTien = amount,
                MaChuyenKhoan = CreateTransferReference(),
                MaGiaoDichKhachHang = NormalizeReference(customerBankReference),
                TenTepBienLai = storedFileName,
                TrangThai = "PENDING",
                NgayTao = DateTime.UtcNow
            };

            try
            {
                _context.YeuCauNapTiens.Add(request);
                await _context.SaveChangesAsync();
                return request;
            }
            catch
            {
                await _evidenceStore.DeleteAsync(storedFileName);
                throw;
            }
        }

        public async Task<YeuCauNapTien> UploadEvidenceAsync(
            string customerId,
            string requestId,
            string? customerBankReference,
            IFormFile paymentSlip)
        {
            ValidateOptionalReference(customerBankReference);
            await EnsureAccountRoleAsync(customerId, "CUSTOMER");
            var request = await _context.YeuCauNapTiens
                .FirstOrDefaultAsync(r => r.IdYeuCauNapTien == requestId && r.IdTaiKhoan == customerId)
                ?? throw new KeyNotFoundException("Top-up request not found.");

            if (request.TrangThai != "PENDING")
                throw new InvalidOperationException("Evidence can only be changed while a request is pending.");

            if (request.TenTepBienLai != null)
                throw new InvalidOperationException("Payment evidence has already been submitted and cannot be replaced.");

            var newFileName = await _evidenceStore.SaveAsync(paymentSlip);
            try
            {
                var normalizedReference = NormalizeReference(customerBankReference);
                var updated = await _context.YeuCauNapTiens
                    .Where(r => r.IdYeuCauNapTien == requestId &&
                                r.IdTaiKhoan == customerId &&
                                r.TrangThai == "PENDING" &&
                                r.TenTepBienLai == null)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(r => r.TenTepBienLai, newFileName)
                        .SetProperty(r => r.MaGiaoDichKhachHang,
                            r => normalizedReference == null ? r.MaGiaoDichKhachHang : normalizedReference));

                if (updated != 1)
                    throw new InvalidOperationException("Evidence can no longer be added to this request.");
            }
            catch
            {
                await _evidenceStore.DeleteAsync(newFileName);
                throw;
            }

            request.TenTepBienLai = newFileName;
            if (!string.IsNullOrWhiteSpace(customerBankReference))
                request.MaGiaoDichKhachHang = NormalizeReference(customerBankReference);
            return request;
        }

        public async Task ApproveAsync(
            string requestId,
            string adminId,
            bool confirmedFundsReceived,
            string verifiedBankReference,
            string? expectedEvidenceFileName = null)
        {
            if (!confirmedFundsReceived)
                throw new InvalidOperationException("Confirm that the transfer was checked and received in BIDV before approval.");
            var bankReference = verifiedBankReference?.Trim();
            if (string.IsNullOrWhiteSpace(bankReference) || bankReference.Length > 100)
                throw new ArgumentException("Enter the actual verified BIDV transaction reference, not a display status.", nameof(verifiedBankReference));
            if (string.Equals(bankReference, "Thành công", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Enter the actual verified BIDV transaction reference, not the status label 'Thành công'.", nameof(verifiedBankReference));

            await EnsureAccountRoleAsync(adminId, "ADMIN");
            var request = await _context.YeuCauNapTiens.AsNoTracking()
                .FirstOrDefaultAsync(r => r.IdYeuCauNapTien == requestId)
                ?? throw new KeyNotFoundException("Top-up request not found.");

            if (request.IdTaiKhoan == adminId)
                throw new InvalidOperationException("An administrator cannot approve their own top-up request.");
            if (request.TrangThai != "PENDING")
                throw new InvalidOperationException("Only pending requests can be approved.");
            if (!string.Equals(request.TenTepBienLai, expectedEvidenceFileName, StringComparison.Ordinal))
                throw new InvalidOperationException("The evidence changed after this review page was opened. Reload the request and inspect it again.");

            // Keep SQLite test operations in-process serialized; SQL Server receives a
            // transaction-scoped application lock shared across all app instances.
            using var localLock = await WalletAccountSerialization.AcquireLocalAsync(_context, request.IdTaiKhoan);
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await WalletAccountSerialization.AcquireSqlServerAsync(_context, request.IdTaiKhoan);

            var referenceAlreadyUsed = await _context.YeuCauNapTiens.AsNoTracking()
                .AnyAsync(r => r.IdYeuCauNapTien != requestId && r.MaGiaoDichXacNhan == bankReference);
            if (referenceAlreadyUsed)
                throw new VerifiedBankReferenceAlreadyUsedException();

            var reviewedAt = DateTime.UtcNow;
            int claimed;
            try
            {
                claimed = await _context.YeuCauNapTiens
                    .Where(r => r.IdYeuCauNapTien == requestId && r.TrangThai == "PENDING")
                    .Where(r => r.TenTepBienLai == expectedEvidenceFileName)
                    .ExecuteUpdateAsync(update => update
                        .SetProperty(r => r.TrangThai, "APPROVED")
                        .SetProperty(r => r.IdAdminXuLy, adminId)
                        .SetProperty(r => r.NgayXuLy, reviewedAt)
                        .SetProperty(r => r.MaGiaoDichXacNhan, bankReference));
            }
            catch (Exception exception) when (IsVerifiedReferenceUniqueViolation(exception))
            {
                throw new VerifiedBankReferenceAlreadyUsedException(exception);
            }

            if (claimed != 1)
                throw new InvalidOperationException("This request has already been reviewed.");

            await _topUpService.CreditVerifiedTransferInCurrentTransactionAsync(requestId, request.IdTaiKhoan, request.SoTien);

            await transaction.CommitAsync();
        }

        private static bool IsVerifiedReferenceUniqueViolation(Exception exception)
        {
            for (Exception? current = exception; current != null; current = current.InnerException)
            {
                if (current is not DbException && current is not DbUpdateException)
                    continue;

                if (current.Message.Contains("IX_YEU_CAU_NAP_TIEN_ma_giao_dich_xac_nhan", StringComparison.OrdinalIgnoreCase) ||
                    current.Message.Contains("YEU_CAU_NAP_TIEN.ma_giao_dich_xac_nhan", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public async Task RejectAsync(string requestId, string adminId, string reason)
        {
            var rejectionReason = reason?.Trim();
            if (string.IsNullOrWhiteSpace(rejectionReason) || rejectionReason.Length > 500)
                throw new ArgumentException("Enter a rejection reason of no more than 500 characters.", nameof(reason));

            await EnsureAccountRoleAsync(adminId, "ADMIN");
            var reviewedAt = DateTime.UtcNow;
            var affected = await _context.YeuCauNapTiens
                .Where(r => r.IdYeuCauNapTien == requestId && r.TrangThai == "PENDING")
                .ExecuteUpdateAsync(update => update
                    .SetProperty(r => r.TrangThai, "REJECTED")
                    .SetProperty(r => r.IdAdminXuLy, adminId)
                    .SetProperty(r => r.NgayXuLy, reviewedAt)
                    .SetProperty(r => r.LyDoTuChoi, rejectionReason));

            if (affected != 1)
                throw new InvalidOperationException("Only pending requests can be rejected.");
        }

        public async Task<TopUpEvidenceDownload?> OpenEvidenceForAdminAsync(string requestId, string adminId)
        {
            await EnsureAccountRoleAsync(adminId, "ADMIN");
            var fileName = await _context.YeuCauNapTiens.AsNoTracking()
                .Where(r => r.IdYeuCauNapTien == requestId)
                .Select(r => r.TenTepBienLai)
                .FirstOrDefaultAsync();

            if (fileName == null)
                return null;

            var stream = await _evidenceStore.OpenReadAsync(fileName);
            return stream == null
                ? null
                : new TopUpEvidenceDownload(stream, _evidenceStore.GetContentType(fileName), "payment-slip" + System.IO.Path.GetExtension(fileName));
        }

        private async Task EnsureAccountRoleAsync(string accountId, string requiredRole)
        {
            var account = await _context.TaiKhoans.AsNoTracking()
                .Where(t => t.IdTaiKhoan == accountId)
                .Select(t => new { t.VaiTro, t.TrangThai })
                .FirstOrDefaultAsync();
            if (account == null || account.VaiTro != requiredRole || account.TrangThai != "ACTIVE")
                throw new UnauthorizedAccessException("The authenticated account is not permitted to perform this action.");
        }

        private static void ValidateAmount(decimal amount)
        {
            if (amount <= 0 || decimal.Truncate(amount) != amount || amount > 999999999999999m)
                throw new ArgumentException("Top-up amount must be a positive whole-VND amount within the supported limit.", nameof(amount));
        }

        private static void ValidateOptionalReference(string? reference)
        {
            if (reference?.Trim().Length > 100)
                throw new ArgumentException("Bank transaction reference must be 100 characters or fewer.", nameof(reference));
        }

        private static string? NormalizeReference(string? reference) =>
            string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();

        private static string CreateTransferReference() =>
            "ECO" + DateTime.UtcNow.ToString("yyMMddHHmmss") + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    }

    public sealed class VerifiedBankReferenceAlreadyUsedException : Exception
    {
        public VerifiedBankReferenceAlreadyUsedException(Exception? innerException = null)
            : base("That verified bank transaction reference has already been recorded.", innerException)
        {
        }
    }
}
