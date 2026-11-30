using System;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "CUSTOMER")]
    public class RentalController : Controller
    {
        private readonly IRentalService _rentalService;
        private readonly ILogger<RentalController> _logger;

        public RentalController(IRentalService rentalService, ILogger<RentalController> logger)
        {
            _rentalService = rentalService;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Scan() => View();

        // Retain the old route as a safe entry point, but never trust an ID from its URL.
        [HttpGet]
        public IActionResult Create(string? id) => RedirectToAction(nameof(Scan));

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PreviewQr(RentalQrViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ModelState.AddModelError(string.Empty, "Scan a valid bicycle QR code and try again.");
                return View("Scan");
            }

            RentalBikeQrInfo? bike;
            try
            {
                bike = await _rentalService.GetBikeByQrAsync(model.QrToken);
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Unable to resolve a bicycle QR token.");
                ModelState.AddModelError(string.Empty, "The bicycle could not be looked up right now. Please try again.");
                return View("Scan");
            }
            if (bike == null)
            {
                ModelState.AddModelError(string.Empty, "That QR code was not recognized. Scan a bicycle QR code and try again.");
                return View("Scan");
            }

            PopulateQrViewModel(model, bike);
            return View("Confirm", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RentFromQr(RentalQrViewModel model)
        {
            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return Forbid();

            if (!ModelState.IsValid)
            {
                ModelState.AddModelError(string.Empty, "Scan a valid bicycle QR code and try again.");
                return View("Scan");
            }

            try
            {
                var rental = await _rentalService.RentBikeByQrAsync(accountId, model.QrToken);
                return View("Result", new RentalResultViewModel
                {
                    RentalId = rental.IdPhieuThue,
                    BikeId = rental.IdXe,
                    Status = rental.TrangThai,
                    StartTimeUtc = rental.ThoiGianBatDau,
                    HourlyPrice = rental.DonGiaApDung
                });
            }
            catch (ArgumentException)
            {
                ModelState.AddModelError(string.Empty, "This bicycle QR code is invalid. Scan the bicycle again.");
            }
            catch (InvalidOperationException)
            {
                ModelState.AddModelError(string.Empty, "The rental is not eligible or this bicycle is no longer available. Check your account and scan again.");
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "QR rental could not be completed for account {AccountId}.", accountId);
                ModelState.AddModelError(string.Empty, "The rental could not be completed right now. Please try again.");
                return View("Scan");
            }

            var bike = await _rentalService.GetBikeByQrAsync(model.QrToken);
            if (bike == null)
                return View("Scan");

            PopulateQrViewModel(model, bike);
            return View("Confirm", model);
        }

        private static void PopulateQrViewModel(RentalQrViewModel model, RentalBikeQrInfo bike)
        {
            model.BikeName = bike.BikeName;
            model.StationName = bike.StationName;
            model.BikeStatus = bike.BikeStatus;
            model.StationStatus = bike.StationStatus;
            model.CurrentHourlyPrice = bike.CurrentHourlyPrice;
            model.CanConfirm = string.Equals(bike.BikeStatus, "AVAILABLE", StringComparison.OrdinalIgnoreCase) &&
                               string.Equals(bike.StationStatus, "ACTIVE", StringComparison.OrdinalIgnoreCase);
        }
    }
}
