using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Configuration;
using EcoBicycle.Data;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "CUSTOMER")]
    public sealed class BankTransferController : Controller
    {
        private readonly EcoBicycleContext _context;
        private readonly IBankTransferRequestService _requestService;
        private readonly BankTransferOptions _options;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<BankTransferController> _logger;

        public BankTransferController(
            EcoBicycleContext context,
            IBankTransferRequestService requestService,
            IOptions<BankTransferOptions> options,
            IWebHostEnvironment environment,
            ILogger<BankTransferController> logger)
        {
            _context = context;
            _requestService = requestService;
            _options = options.Value;
            _environment = environment;
            _logger = logger;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return Forbid();

            var model = await BuildPageAsync(accountId, new BankTransferRequestFormViewModel());
            return model == null ? NotFound() : View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> Create(BankTransferIndexViewModel model)
        {
            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return Forbid();

            if (!IsBankConfigured())
                ModelState.AddModelError(string.Empty, "Bank transfer details have not been configured yet.");

            if (!ModelState.IsValid)
                return await RenderIndexAsync(accountId, model.Form);

            try
            {
                var request = await _requestService.CreateAsync(
                    accountId,
                    model.Form.Amount,
                    model.Form.BankTransactionReference,
                    model.Form.PaymentSlip);

                TempData["BankTransferMessage"] = $"Request created as PENDING. Transfer reference: {request.MaChuyenKhoan}. Wallet credit is not applied until an administrator verifies the transfer.";
                TempData["NewTopUpAmount"] = request.SoTien.ToString("N0");
                TempData["NewTopUpTransferReference"] = request.MaChuyenKhoan;
                return RedirectToAction(nameof(Index));
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (ArgumentException)
            {
                ModelState.AddModelError(string.Empty, "Check the amount, bank transaction reference and payment slip file, then try again.");
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Could not create a bank transfer request for customer {CustomerId}.", accountId);
                ModelState.AddModelError(string.Empty, "The request could not be saved. Please try again.");
            }

            return await RenderIndexAsync(accountId, model.Form);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(6 * 1024 * 1024)]
        public async Task<IActionResult> UploadEvidence(string id, UploadBankTransferEvidenceViewModel model)
        {
            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return Forbid();
            if (!ModelState.IsValid)
            {
                TempData["BankTransferError"] = "Choose a valid payment slip file and try again.";
                return RedirectToAction(nameof(Index));
            }

            try
            {
                await _requestService.UploadEvidenceAsync(accountId, id, model.BankTransactionReference, model.PaymentSlip!);
                TempData["BankTransferMessage"] = "Payment evidence saved. The request remains PENDING and the wallet was not credited.";
            }
            catch (UnauthorizedAccessException)
            {
                return Forbid();
            }
            catch (ArgumentException)
            {
                TempData["BankTransferError"] = "The payment slip is invalid. Upload a PNG, JPEG, WebP or PDF file no larger than 5 MB.";
            }
            catch (InvalidOperationException)
            {
                TempData["BankTransferError"] = "Evidence can only be uploaded while your request is pending.";
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Could not upload evidence for top-up request {RequestId}.", id);
                TempData["BankTransferError"] = "The payment slip could not be saved. Please try again.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public IActionResult ReceiveQr()
        {
            var path = ResolveLocalQrImagePath(_options.QrImagePath);
            if (path == null)
                return NotFound();

            var stream = System.IO.File.OpenRead(path);
            var contentType = DetectImageContentType(stream);
            if (contentType == null)
            {
                stream.Dispose();
                return NotFound();
            }

            stream.Position = 0;
            return File(stream, contentType);
        }

        private async Task<IActionResult> RenderIndexAsync(string accountId, BankTransferRequestFormViewModel form)
        {
            var model = await BuildPageAsync(accountId, form);
            return model == null ? NotFound() : View("Index", model);
        }

        private async Task<BankTransferIndexViewModel?> BuildPageAsync(string accountId, BankTransferRequestFormViewModel form)
        {
            var wallet = await _context.ViDienTus.AsNoTracking()
                .FirstOrDefaultAsync(v => v.IdTaiKhoan == accountId);
            if (wallet == null)
                return null;

            var requests = await _context.YeuCauNapTiens.AsNoTracking()
                .Where(r => r.IdTaiKhoan == accountId)
                .OrderByDescending(r => r.NgayTao)
                .Select(r => new BankTransferHistoryItemViewModel
                {
                    RequestId = r.IdYeuCauNapTien,
                    Amount = r.SoTien,
                    TransferReference = r.MaChuyenKhoan,
                    BankTransactionReference = r.MaGiaoDichKhachHang,
                    Status = r.TrangThai,
                    RejectionReason = r.LyDoTuChoi,
                    CreatedAt = r.NgayTao,
                    HasEvidence = !string.IsNullOrWhiteSpace(r.TenTepBienLai)
                })
                .ToListAsync();

            return new BankTransferIndexViewModel
            {
                WalletBalance = wallet.SoDuKhaDung,
                BankName = _options.BankName,
                BeneficiaryName = _options.BeneficiaryName,
                AccountNumber = _options.AccountNumber,
                QrImageUrl = ResolveLocalQrImageUrl(_options.QrImagePath),
                IsBankConfigured = IsBankConfigured(),
                Form = form,
                Requests = requests
            };
        }

        private bool IsBankConfigured() =>
            !string.IsNullOrWhiteSpace(_options.BankName) &&
            !string.IsNullOrWhiteSpace(_options.BeneficiaryName) &&
            !string.IsNullOrWhiteSpace(_options.AccountNumber);

        private string? ResolveLocalQrImageUrl(string? configuredPath) =>
            ResolveLocalQrImagePath(configuredPath) == null ? null : Url.Action(nameof(ReceiveQr));

        private string? ResolveLocalQrImagePath(string? configuredPath)
        {
            if (string.IsNullOrWhiteSpace(configuredPath))
                return null;

            var relativePath = configuredPath.Trim().Replace('\\', '/');
            if (relativePath.StartsWith("~/", StringComparison.Ordinal))
                relativePath = relativePath[2..];
            relativePath = relativePath.TrimStart('/');
            var extension = Path.GetExtension(relativePath).ToLowerInvariant();
            if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp") ||
                relativePath.Contains('?') || relativePath.Contains('#'))
                return null;

            var webRoot = _environment.WebRootPath ?? Path.Combine(_environment.ContentRootPath, "wwwroot");
            var fullPath = Path.GetFullPath(Path.Combine(webRoot, relativePath));
            var relativeToRoot = Path.GetRelativePath(webRoot, fullPath);
            if (relativeToRoot.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relativeToRoot) || !System.IO.File.Exists(fullPath))
                return null;

            using var stream = System.IO.File.OpenRead(fullPath);
            return DetectImageContentType(stream) == null ? null : fullPath;
        }

        private static string? DetectImageContentType(Stream stream)
        {
            Span<byte> header = stackalloc byte[12];
            var read = stream.Read(header);
            stream.Position = 0;

            if (read >= 8 && header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                return "image/png";
            if (read >= 3 && header[0] == 0xff && header[1] == 0xd8 && header[2] == 0xff)
                return "image/jpeg";
            if (read >= 12 &&
                System.Text.Encoding.ASCII.GetString(header[..4]) == "RIFF" &&
                System.Text.Encoding.ASCII.GetString(header[8..12]) == "WEBP")
                return "image/webp";

            return null;
        }
    }
}
