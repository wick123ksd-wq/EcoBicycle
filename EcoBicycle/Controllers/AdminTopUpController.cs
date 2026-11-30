using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "ADMIN")]
    public sealed class AdminTopUpController : Controller
    {
        private readonly EcoBicycleContext _context;
        private readonly IBankTransferRequestService _requestService;
        private readonly ILogger<AdminTopUpController> _logger;

        public AdminTopUpController(
            EcoBicycleContext context,
            IBankTransferRequestService requestService,
            ILogger<AdminTopUpController> logger)
        {
            _context = context;
            _requestService = requestService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var requests = await _context.YeuCauNapTiens.AsNoTracking()
                .Include(r => r.KhachHang)
                .Where(r => r.TrangThai == "PENDING")
                .OrderBy(r => r.NgayTao)
                .Select(r => new AdminPendingTopUpViewModel
                {
                    RequestId = r.IdYeuCauNapTien,
                    CustomerName = r.KhachHang.HoTen,
                    CustomerEmail = r.KhachHang.Email,
                    Amount = r.SoTien,
                    TransferReference = r.MaChuyenKhoan,
                    CustomerBankTransactionReference = r.MaGiaoDichKhachHang,
                    EvidenceUrl = r.TenTepBienLai == null ? null : Url.Action(nameof(Evidence), new { id = r.IdYeuCauNapTien }),
                    CreatedAt = r.NgayTao
                })
                .ToListAsync();

            return View(requests);
        }

        [HttpGet]
        public async Task<IActionResult> Approve(string id)
        {
            var request = await _context.YeuCauNapTiens.AsNoTracking()
                .Include(r => r.KhachHang)
                .FirstOrDefaultAsync(r => r.IdYeuCauNapTien == id && r.TrangThai == "PENDING");
            if (request == null)
                return NotFound();

            return View(ToApprovalViewModel(request));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(string id, ApproveBankTransferViewModel model)
        {
            var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(adminId))
                return Forbid();
            if (!model.ConfirmedFundsReceived)
                ModelState.AddModelError(nameof(model.ConfirmedFundsReceived), "Confirm that you checked the transfer in BIDV and the money was received.");

            if (!ModelState.IsValid)
            {
                var pending = await FindPendingRequestAsync(id);
                return pending == null ? NotFound() : View(ToApprovalViewModel(pending, model.BankTransactionReference));
            }

            try
            {
                await _requestService.ApproveAsync(id, adminId, model.ConfirmedFundsReceived, model.BankTransactionReference, model.EvidenceSnapshot);
                TempData["AdminTopUpMessage"] = "The transfer was approved and its wallet credit was recorded.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (VerifiedBankReferenceAlreadyUsedException)
            {
                ModelState.AddModelError(nameof(model.BankTransactionReference),
                    "Mã giao dịch BIDV này đã được ghi nhận. Hãy đối chiếu lại mã thực tế trong BIDV.");
                var pending = await FindPendingRequestAsync(id);
                return pending == null ? NotFound() : View(ToApprovalViewModel(pending, model.BankTransactionReference));
            }
            catch (ArgumentException)
            {
                ModelState.AddModelError(nameof(model.BankTransactionReference),
                    "Hãy nhập mã giao dịch thực tế đã đối chiếu trong BIDV; không nhập nội dung trạng thái.");
                var pending = await FindPendingRequestAsync(id);
                return pending == null ? NotFound() : View(ToApprovalViewModel(pending, model.BankTransactionReference));
            }
            catch (InvalidOperationException)
            {
                TempData["AdminTopUpError"] = "This request could not be approved. It may already have been reviewed.";
            }
            catch (DbUpdateException exception)
            {
                _logger.LogWarning(exception, "Verified bank reference could not be used for top-up request {RequestId}.", id);
                TempData["AdminTopUpError"] = "That bank transaction reference may already be recorded. Verify it and try again.";
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Approval failed for top-up request {RequestId}.", id);
                TempData["AdminTopUpError"] = "The request could not be approved. No wallet credit was applied.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(string id, RejectBankTransferViewModel model)
        {
            var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(adminId))
                return Forbid();
            if (!ModelState.IsValid)
            {
                TempData["AdminTopUpError"] = "Enter a rejection reason of no more than 500 characters.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                await _requestService.RejectAsync(id, adminId, model.Reason);
                TempData["AdminTopUpMessage"] = "The request was rejected. The wallet was not credited.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (ArgumentException)
            {
                TempData["AdminTopUpError"] = "Enter a valid rejection reason.";
            }
            catch (InvalidOperationException)
            {
                TempData["AdminTopUpError"] = "This request is no longer pending.";
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Rejection failed for top-up request {RequestId}.", id);
                TempData["AdminTopUpError"] = "The request could not be rejected. Please try again.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Evidence(string id)
        {
            var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(adminId))
                return Forbid();

            try
            {
                var evidence = await _requestService.OpenEvidenceForAdminAsync(id, adminId);
                if (evidence == null)
                    return NotFound();
                Response.Headers.CacheControl = "no-store";
                return File(evidence.Content, evidence.ContentType, evidence.FileName);
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
        }

        private Task<Models.YeuCauNapTien?> FindPendingRequestAsync(string id) =>
            _context.YeuCauNapTiens.AsNoTracking()
                .Include(r => r.KhachHang)
                .FirstOrDefaultAsync(r => r.IdYeuCauNapTien == id && r.TrangThai == "PENDING");

        private ApproveBankTransferViewModel ToApprovalViewModel(Models.YeuCauNapTien request, string? bankReference = null) => new()
        {
            RequestId = request.IdYeuCauNapTien,
            CustomerName = request.KhachHang.HoTen,
            Amount = request.SoTien,
            TransferReference = request.MaChuyenKhoan,
            CustomerBankTransactionReference = request.MaGiaoDichKhachHang,
            EvidenceUrl = request.TenTepBienLai == null ? null : Url.Action(nameof(Evidence), new { id = request.IdYeuCauNapTien }),
            EvidenceSnapshot = request.TenTepBienLai,
            BankTransactionReference = bankReference ?? string.Empty
        };
    }
}
