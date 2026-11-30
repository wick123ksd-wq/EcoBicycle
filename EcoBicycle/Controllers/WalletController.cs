using System.Security.Claims;
using EcoBicycle.Data;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Controllers;

[Authorize(Roles = "CUSTOMER")]
public sealed class WalletController : Controller
{
    private const int PageSize = 20;
    private readonly EcoBicycleContext _context;

    public WalletController(EcoBicycleContext context) => _context = context;

    [HttpGet]
    public async Task<IActionResult> Index(
        int transactionPage = 1,
        int debtPage = 1,
        int repaymentPage = 1,
        int requestPage = 1)
    {
        var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(customerId))
            return Forbid();

        var wallet = await _context.ViDienTus.AsNoTracking()
            .Where(v => v.IdTaiKhoan == customerId)
            .Select(v => new { v.IdVi, v.SoDuKhaDung, v.NgayCapNhat })
            .SingleOrDefaultAsync();
        if (wallet == null)
            return NotFound();

        var outstandingDebt = await _context.KhoanNos.AsNoTracking()
            .Where(k => k.IdTaiKhoan == customerId && k.SoTienConLai > 0)
            .SumAsync(k => (decimal?)k.SoTienConLai) ?? 0m;

        // DEBT_PAYMENT ledger rows are represented in the dedicated repayment section below.
        // This keeps a repayment from appearing twice on the page.
        var transactionQuery = _context.GiaoDichVis.AsNoTracking()
            .Where(t => t.IdVi == wallet.IdVi && t.LoaiGiaoDich != "DEBT_PAYMENT")
            .OrderByDescending(t => t.ThoiGianTao)
            .ThenByDescending(t => t.IdGiaoDich)
            .Select(t => new WalletTransactionItemViewModel
            {
                TransactionId = t.IdGiaoDich,
                Type = t.LoaiGiaoDich,
                Status = t.TrangThai,
                Amount = t.SoTien,
                CreatedAt = t.ThoiGianTao,
                RelatedRentalId = t.PhieuThue != null && t.PhieuThue.IdTaiKhoan == customerId
                    ? t.IdPhieuThue
                    : null,
                BicycleName = t.PhieuThue != null && t.PhieuThue.IdTaiKhoan == customerId
                    ? t.PhieuThue.XeDap.TenXe
                    : null,
                TopUpReference = _context.YeuCauNapTiens.AsNoTracking()
                    .Where(r => r.IdTaiKhoan == customerId && r.IdGiaoDichVi == t.IdGiaoDich)
                    .Select(r => r.MaChuyenKhoan)
                    .FirstOrDefault()
            });
        var transactions = await LoadPageAsync(transactionQuery, transactionPage);
        await AddReturnBreakdownsAsync(transactions.Items, customerId);

        var debtQuery = _context.KhoanNos.AsNoTracking()
            .Where(k => k.IdTaiKhoan == customerId)
            .OrderByDescending(k => k.NgayTao)
            .ThenByDescending(k => k.IdKhoanNo)
            .Select(k => new WalletDebtItemViewModel
            {
                DebtId = k.IdKhoanNo,
                OriginalAmount = k.SoTienBanDau,
                RemainingAmount = k.SoTienConLai,
                AmountPaid = k.SoTienBanDau - k.SoTienConLai,
                Status = k.TrangThai,
                CreatedAt = k.NgayTao,
                RelatedRentalId = k.PhieuThue.IdTaiKhoan == customerId ? k.IdPhieuThue : null,
                BicycleName = k.PhieuThue.IdTaiKhoan == customerId ? k.PhieuThue.XeDap.TenXe : null
            });
        var debts = await LoadPageAsync(debtQuery, debtPage);

        var repaymentQuery = _context.ThanhToanNos.AsNoTracking()
            .Where(p => p.KhoanNo.IdTaiKhoan == customerId)
            .OrderByDescending(p => p.ThoiGianThanhToan)
            .ThenByDescending(p => p.IdThanhToanNo)
            .Select(p => new WalletDebtRepaymentItemViewModel
            {
                RepaymentId = p.IdThanhToanNo,
                DebtId = p.IdKhoanNo,
                Amount = p.SoTien,
                PaidAt = p.ThoiGianThanhToan,
                LedgerStatus = p.GiaoDichVi.TrangThai,
                RelatedRentalId = p.KhoanNo.PhieuThue.IdTaiKhoan == customerId
                    ? p.KhoanNo.IdPhieuThue
                    : null,
                BicycleName = p.KhoanNo.PhieuThue.IdTaiKhoan == customerId
                    ? p.KhoanNo.PhieuThue.XeDap.TenXe
                    : null
            });
        var repayments = await LoadPageAsync(repaymentQuery, repaymentPage);

        var requestQuery = _context.YeuCauNapTiens.AsNoTracking()
            .Where(r => r.IdTaiKhoan == customerId)
            .OrderByDescending(r => r.NgayTao)
            .ThenByDescending(r => r.IdYeuCauNapTien)
            .Select(r => new WalletTopUpRequestItemViewModel
            {
                RequestId = r.IdYeuCauNapTien,
                Amount = r.SoTien,
                TransferReference = r.MaChuyenKhoan,
                CustomerBankReference = r.MaGiaoDichKhachHang,
                Status = r.TrangThai,
                CreatedAt = r.NgayTao
            });
        var requests = await LoadPageAsync(requestQuery, requestPage);

        return View(new WalletHistoryIndexViewModel
        {
            WalletBalance = wallet.SoDuKhaDung,
            WalletUpdatedAt = wallet.NgayCapNhat,
            OutstandingDebt = outstandingDebt,
            Transactions = transactions,
            Debts = debts,
            Repayments = repayments,
            TopUpRequests = requests
        });
    }

    private async Task AddReturnBreakdownsAsync(
        IReadOnlyList<WalletTransactionItemViewModel> transactions,
        string customerId)
    {
        var returns = transactions
            .Where(t => t.Type == "RETURN" && t.RelatedRentalId != null)
            .ToList();
        if (returns.Count == 0)
            return;

        var rentalIds = returns.Select(t => t.RelatedRentalId!).Distinct().ToList();
        var linkedDebts = await _context.KhoanNos.AsNoTracking()
            .Where(k => rentalIds.Contains(k.IdPhieuThue))
            .Select(k => new { k.IdPhieuThue, k.IdTaiKhoan, k.SoTienBanDau })
            .ToListAsync();

        foreach (var item in returns)
        {
            var fee = Math.Abs(item.Amount);
            var debts = linkedDebts.Where(k => k.IdPhieuThue == item.RelatedRentalId).ToList();
            if (debts.Count > 1 || debts.Any(k => k.IdTaiKhoan != customerId))
                continue;

            var debtCreated = debts.Count == 0 ? 0m : debts[0].SoTienBanDau;
            if (debtCreated < 0m || debtCreated > fee)
                continue;

            item.ReturnFee = fee;
            item.DebtCreatedForReturn = debtCreated;
            item.WalletPaidForReturn = fee - debtCreated;
            item.ReturnBreakdownAvailable = true;
        }
    }

    private static async Task<WalletHistoryPage<T>> LoadPageAsync<T>(IQueryable<T> query, int requestedPage)
    {
        var totalItems = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalItems / (double)PageSize));
        var pageNumber = Math.Clamp(requestedPage, 1, totalPages);
        var items = await query.Skip((pageNumber - 1) * PageSize).Take(PageSize).ToListAsync();

        return new WalletHistoryPage<T>
        {
            Items = items,
            PageNumber = pageNumber,
            TotalPages = totalPages,
            TotalItems = totalItems
        };
    }
}
