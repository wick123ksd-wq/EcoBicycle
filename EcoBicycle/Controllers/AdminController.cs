using System;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "ADMIN")]
    public class AdminController : Controller
    {
        private readonly EcoBicycleContext _context;
        private readonly IBicycleQrCodeService _qrCodeService;

        public AdminController(EcoBicycleContext context, IBicycleQrCodeService qrCodeService)
        {
            _context = context;
            _qrCodeService = qrCodeService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var now = DateTime.UtcNow;

            var model = new AdminDashboardViewModel
            {
                TotalCustomers = await _context.TaiKhoans
                    .CountAsync(x => x.VaiTro == "CUSTOMER"),

                TotalStations = await _context.TramXes.CountAsync(),

                ActiveStations = await _context.TramXes
                    .CountAsync(x => x.TrangThai == "ACTIVE"),

                TotalBicycles = await _context.XeDaps.CountAsync(),

                AvailableBicycles = await _context.XeDaps
                    .CountAsync(x => x.TrangThai == "AVAILABLE" && x.TramXe.TrangThai == "ACTIVE"),

                RentedBicycles = await _context.XeDaps
                    .CountAsync(x => x.TrangThai == "RENTED"),

                ActiveRentals = await _context.PhieuThus
                    .CountAsync(x => x.TrangThai == "ACTIVE"),

                EffectivePricingPolicies = await _context.ChinhSachGiaThues
                    .CountAsync(x =>
                        x.NgayBatDau <= now &&
                        (x.NgayKetThuc == null || x.NgayKetThuc >= now))
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> PricingPolicies()
        {
            var now = DateTime.UtcNow;
            var policies = await _context.ChinhSachGiaThues
                .AsNoTracking()
                .OrderBy(p => p.NgayBatDau)
                .ThenBy(p => p.IdChinhSach)
                .Select(p => new AdminPricingPolicyListItemViewModel
                {
                    IdChinhSach = p.IdChinhSach,
                    DonGiaGio = p.DonGiaGio,
                    NgayBatDau = p.NgayBatDau,
                    NgayKetThuc = p.NgayKetThuc
                })
                .ToListAsync();

            policies = policies.Select(p => new AdminPricingPolicyListItemViewModel
            {
                IdChinhSach = p.IdChinhSach,
                DonGiaGio = p.DonGiaGio,
                NgayBatDau = p.NgayBatDau,
                NgayKetThuc = p.NgayKetThuc,
                TrangThai = AdminPricingPolicyListItemViewModel.ClassifyStatus(p.NgayBatDau, p.NgayKetThuc, now)
            }).ToList();

            return View(policies);
        }

        [HttpGet]
        public async Task<IActionResult> Stations()
        {
            var stations = await _context.TramXes
                .AsNoTracking()
                .OrderBy(s => s.TenTram)
                .Select(s => new AdminStationListItemViewModel
                {
                    IdTram = s.IdTram,
                    TenTram = s.TenTram,
                    DiaChi = s.DiaChi,
                    SucChua = s.SucChua,
                    TrangThai = s.TrangThai,
                    SoXe = s.XeDaps.Count()
                })
                .ToListAsync();

            return View(stations);
        }

        [HttpGet]
        public IActionResult CreateStation() => View(new AdminStationViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateStation(AdminStationViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var station = new TramXe
            {
                IdTram = Guid.NewGuid().ToString(),
                TenTram = model.TenTram.Trim(),
                DiaChi = model.DiaChi.Trim(),
                SucChua = model.SucChua,
                TrangThai = "ACTIVE"
            };

            await _context.TramXes.AddAsync(station);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã tạo trạm xe thành công.";
            return RedirectToAction(nameof(Stations));
        }

        [HttpGet]
        public async Task<IActionResult> EditStation(string id)
        {
            var station = await _context.TramXes.AsNoTracking()
                .Where(s => s.IdTram == id)
                .Select(s => new AdminStationViewModel
                {
                    IdTram = s.IdTram,
                    TenTram = s.TenTram,
                    DiaChi = s.DiaChi,
                    SucChua = s.SucChua,
                    SoXeHienTai = s.XeDaps.Count()
                })
                .FirstOrDefaultAsync();

            return station == null ? NotFound() : View(station);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditStation(AdminStationViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateStationBikeCountAsync(model);
                return View(model);
            }

            // This matches bicycle creation's serializable capacity check so concurrent
            // additions and capacity reductions cannot both commit an over-capacity state.
            await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var station = await _context.TramXes.FirstOrDefaultAsync(s => s.IdTram == model.IdTram);
            if (station == null)
            {
                await transaction.RollbackAsync();
                return NotFound();
            }

            var currentBikeCount = await _context.XeDaps.CountAsync(b => b.IdTram == station.IdTram);
            if (model.SucChua < currentBikeCount)
            {
                await transaction.RollbackAsync();
                model.SoXeHienTai = currentBikeCount;
                ModelState.AddModelError(nameof(model.SucChua),
                    $"Sức chứa không thể thấp hơn số xe hiện có ({currentBikeCount}).");
                return View(model);
            }

            station.TenTram = model.TenTram.Trim();
            station.DiaChi = model.DiaChi.Trim();
            station.SucChua = model.SucChua;
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = "Đã cập nhật thông tin trạm xe.";
            return RedirectToAction(nameof(Stations));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> ActivateStation(string id) => SetStationStatusAsync(id, "ACTIVE");

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> DeactivateStation(string id) => SetStationStatusAsync(id, "INACTIVE");

        private async Task<IActionResult> SetStationStatusAsync(string id, string status)
        {
            var station = await _context.TramXes.FirstOrDefaultAsync(s => s.IdTram == id);
            if (station == null)
                return NotFound();

            station.TrangThai = status;
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = status == "ACTIVE"
                ? "Đã kích hoạt trạm xe."
                : "Đã ngừng hoạt động trạm xe. Các lượt thuê hiện có vẫn có thể được trả; xe tại trạm này không thể thuê cho đến khi trạm được kích hoạt lại hoặc xe được chuyển đến trạm đang hoạt động.";
            return RedirectToAction(nameof(Stations));
        }

        private async Task PopulateStationBikeCountAsync(AdminStationViewModel model)
        {
            model.SoXeHienTai = await _context.XeDaps.CountAsync(b => b.IdTram == model.IdTram);
        }

        // GET: /Admin/Bicycles
        [HttpGet]
        public async Task<IActionResult> Bicycles()
        {
            var bicycles = await _context.XeDaps
                .AsNoTracking()
                .Include(x => x.TramXe)
                .OrderBy(x => x.TenXe)
                .ToListAsync();

            return View(bicycles);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> MarkBicycleBroken(string id) =>
            ChangeBicycleStatusAsync(id, "AVAILABLE", null, "BROKEN", "Đã đánh dấu xe bị hỏng.");

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> SuspendBicycle(string id) =>
            ChangeBicycleStatusAsync(id, "AVAILABLE", null, "SUSPENDED", "Đã tạm ngưng cho thuê xe.");

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> RestoreBicycle(string id) =>
            ChangeBicycleStatusAsync(id, "BROKEN", "SUSPENDED", "AVAILABLE", "Xe đã được khôi phục và có thể cho thuê.");

        private async Task<IActionResult> ChangeBicycleStatusAsync(
            string id,
            string allowedCurrentStatus1,
            string? allowedCurrentStatus2,
            string newStatus,
            string successMessage)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var eligibleBicycles = _context.XeDaps.Where(b =>
                b.IdXe == id &&
                (b.TrangThai == allowedCurrentStatus1 ||
                 (allowedCurrentStatus2 != null && b.TrangThai == allowedCurrentStatus2)) &&
                !_context.PhieuThues.Any(r => r.IdXe == b.IdXe && r.TrangThai == "ACTIVE"));

            // A single conditional UPDATE makes the status transition atomic with
            // respect to RentalService's AVAILABLE -> RENTED claim.
            var changed = await eligibleBicycles.ExecuteUpdateAsync(update =>
                update.SetProperty(b => b.TrangThai, newStatus));

            if (changed == 1)
            {
                TempData["SuccessMessage"] = successMessage;
                return RedirectToAction(nameof(Bicycles));
            }

            var bicycle = await _context.XeDaps.AsNoTracking()
                .FirstOrDefaultAsync(b => b.IdXe == id);
            if (bicycle == null)
                return NotFound();

            var hasActiveRental = await _context.PhieuThues
                .AnyAsync(r => r.IdXe == id && r.TrangThai == "ACTIVE");
            TempData["ErrorMessage"] = hasActiveRental
                ? "Xe đang có lượt thuê hoạt động. Chỉ có thể cập nhật trạng thái sau khi khách hàng trả xe."
                : "Không thể thực hiện chuyển trạng thái này từ trạng thái hiện tại của xe.";

            return RedirectToAction(nameof(Bicycles));
        }

        [HttpGet]
        public async Task<IActionResult> BicycleDetails(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var bicycle = await _context.XeDaps.AsNoTracking()
                .Include(x => x.TramXe)
                .FirstOrDefaultAsync(x => x.IdXe == id);

            return bicycle == null ? NotFound() : View("BicycleDetails", bicycle);
        }

        [HttpGet]
        public async Task<IActionResult> BicycleQr(string id, bool download = false)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var qrValue = await _context.XeDaps.AsNoTracking()
                .Where(x => x.IdXe == id)
                .Select(x => x.MaQr)
                .FirstOrDefaultAsync();

            if (qrValue == null)
                return NotFound();

            var svg = _qrCodeService.GenerateSvg(qrValue);
            Response.Headers.CacheControl = "no-store";
            if (download)
                return File(Encoding.UTF8.GetBytes(svg), "image/svg+xml", $"bicycle-{id}-qr.svg");

            return Content(svg, "image/svg+xml", Encoding.UTF8);
        }

        // GET: /Admin/CreateBicycle
        [HttpGet]
        public async Task<IActionResult> CreateBicycle()
        {
            var model = new AdminCreateBicycleViewModel();
            await PopulateActiveStationsAsync(model);

            return View(model);
        }

        // POST: /Admin/CreateBicycle
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBicycle(
            AdminCreateBicycleViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateActiveStationsAsync(model);
                return View(model);
            }

            // Use a serializable transaction to protect the
            // station capacity check from concurrent additions.
            await using var transaction =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            var station = await _context.TramXes
                .FirstOrDefaultAsync(s =>
                    s.IdTram == model.IdTram &&
                    s.TrangThai == "ACTIVE");

            if (station == null)
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(
                    nameof(model.IdTram),
                    "Selected station is not available.");

                await PopulateActiveStationsAsync(model);
                return View(model);
            }

            var currentBikeCount = await _context.XeDaps
                .CountAsync(x => x.IdTram == station.IdTram);

            if (currentBikeCount >= station.SucChua)
            {
                await transaction.RollbackAsync();

                ModelState.AddModelError(
                    nameof(model.IdTram),
                    "This station has reached its capacity.");

                await PopulateActiveStationsAsync(model);
                return View(model);
            }

            var bike = new XeDap
            {
                IdXe = Guid.NewGuid().ToString(),
                IdTram = station.IdTram,
                MaQr = "ECO-QR-" + Guid.NewGuid().ToString(),
                TenXe = model.TenXe.Trim(),
                TrangThai = "AVAILABLE"
            };

            await _context.XeDaps.AddAsync(bike);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] =
                "Bicycle created successfully.";

            return RedirectToAction(nameof(Bicycles));
        }

        private async Task PopulateActiveStationsAsync(
            AdminCreateBicycleViewModel model)
        {
            var stations = await _context.TramXes
                .AsNoTracking()
                .Where(s => s.TrangThai == "ACTIVE")
                .OrderBy(s => s.TenTram)
                .Select(s => new
                {
                    s.IdTram,
                    s.TenTram,
                    s.DiaChi,
                    s.SucChua,
                    CurrentBikes = s.XeDaps.Count()
                })
                .ToListAsync();

            model.Stations = stations.Select(s =>
                new SelectListItem
                {
                    Value = s.IdTram,
                    Text = $"{s.TenTram} - {s.DiaChi} " +
                           $"(Available spaces: " +
                           $"{Math.Max(0, s.SucChua - s.CurrentBikes)})",
                    Disabled = s.CurrentBikes >= s.SucChua
                }).ToList();
        }
    }
}
