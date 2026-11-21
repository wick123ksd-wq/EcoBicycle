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

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "CUSTOMER")]
    public class RentalController : Controller
    {
        private readonly IRentalService _rentalService;
        private readonly EcoBicycleContext _context;

        public RentalController(IRentalService rentalService, EcoBicycleContext context)
        {
            _rentalService = rentalService;
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Create(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return NotFound();

            var bike = await _context.XeDaps.AsNoTracking()
                .Where(x => x.IdXe == id && x.TrangThai == "AVAILABLE")
                .Select(x => new RentalCreateViewModel
                {
                    BikeId = x.IdXe,
                    BikeName = x.TenXe,
                    StationId = x.IdTram
                })
                .FirstOrDefaultAsync();

            return bike == null ? NotFound() : View(bike);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Rent(RentalCreateViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateBikeDisplayAsync(model);
                return View("Create", model);
            }

            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return Forbid();

            try
            {
                var rental = await _rentalService.RentBikeAsync(accountId, model.BikeId);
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
                ModelState.AddModelError(string.Empty, "The bicycle could not be found or rented. Refresh the station page and try again.");
            }
            catch (InvalidOperationException)
            {
                ModelState.AddModelError(string.Empty, "The rental could not be completed. Check account eligibility, wallet balance, bicycle availability, and pricing, then try again.");
            }

            await PopulateBikeDisplayAsync(model);
            return View("Create", model);
        }

        private async Task PopulateBikeDisplayAsync(RentalCreateViewModel model)
        {
            var bike = await _context.XeDaps.AsNoTracking()
                .FirstOrDefaultAsync(x => x.IdXe == model.BikeId);
            if (bike != null)
            {
                model.BikeName = bike.TenXe;
                model.StationId = bike.IdTram;
            }
        }
    }
}
