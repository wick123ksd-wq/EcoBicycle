using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "CUSTOMER")]
    public class ReturnController : Controller
    {
        private readonly EcoBicycleContext _context;
        private readonly IReturnService _returnService;

        public ReturnController(EcoBicycleContext context, IReturnService returnService)
        {
            _context = context;
            _returnService = returnService;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(customerId))
                return Forbid();

            return View(await LoadActiveRentalsAsync(customerId));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Return(ReturnRequestViewModel model)
        {
            var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(customerId))
                return Forbid();

            if (!ModelState.IsValid)
            {
                var invalidModel = await LoadActiveRentalsAsync(customerId);
                invalidModel.ErrorMessage = "Select an active bicycle rental and try again.";
                return View("Index", invalidModel);
            }

            PhieuThue rental;
            try
            {
                rental = await _returnService.ReturnBikeAsync(model.RentalId, customerId);
            }
            catch (ArgumentException)
            {
                return NotFound();
            }
            catch (InvalidOperationException)
            {
                var current = await LoadActiveRentalsAsync(customerId);
                current.ErrorMessage = "This rental could not be returned. It may already have been returned or may need assistance.";
                return View("Index", current);
            }

            var duration = rental.ThoiGianKetThuc!.Value - rental.ThoiGianBatDau;
            var billableHours = (int)((duration.Ticks + TimeSpan.TicksPerHour - 1) / TimeSpan.TicksPerHour);
            var walletBalance = await _context.ViDienTus.AsNoTracking()
                .Where(v => v.IdTaiKhoan == customerId)
                .Select(v => v.SoDuKhaDung)
                .SingleAsync();
            var debtCreated = await _context.KhoanNos.AsNoTracking()
                .Where(k => k.IdPhieuThue == rental.IdPhieuThue)
                .Select(k => (decimal?)k.SoTienBanDau)
                .SingleOrDefaultAsync() ?? 0m;

            return View("Result", new ReturnResultViewModel
            {
                RentalId = rental.IdPhieuThue,
                BikeName = rental.XeDap.TenXe,
                Duration = duration,
                BillableHours = billableHours,
                SavedHourlyPrice = rental.DonGiaApDung,
                FinalFee = rental.ChiPhiThucTe!.Value,
                WalletBalanceAfter = walletBalance,
                DebtCreated = debtCreated,
                RentalStatus = rental.TrangThai,
                BikeStatus = rental.XeDap.TrangThai
            });
        }

        private async Task<ReturnIndexViewModel> LoadActiveRentalsAsync(string customerId)
        {
            var activeRentals = await _context.PhieuThues.AsNoTracking()
                .Where(p => p.IdTaiKhoan == customerId && p.TrangThai == "ACTIVE")
                .OrderBy(p => p.ThoiGianBatDau)
                .Select(p => new ActiveRentalViewModel
                {
                    RentalId = p.IdPhieuThue,
                    BikeName = p.XeDap.TenXe,
                    StartTimeUtc = p.ThoiGianBatDau,
                    SavedHourlyPrice = p.DonGiaApDung
                })
                .ToListAsync();

            return new ReturnIndexViewModel { ActiveRentals = activeRentals };
        }
    }
}
