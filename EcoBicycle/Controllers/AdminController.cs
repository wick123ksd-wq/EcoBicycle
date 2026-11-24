using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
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

        public AdminController(EcoBicycleContext context)
        {
            _context = context;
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
                    .CountAsync(x => x.TrangThai == "AVAILABLE"),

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
