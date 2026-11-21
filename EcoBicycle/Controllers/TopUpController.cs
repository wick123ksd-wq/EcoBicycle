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
    public class TopUpController : Controller
    {
        private readonly EcoBicycleContext _context;
        private readonly IDevelopmentTopUpService _developmentTopUpService;
        private readonly IDevelopmentTopUpAccessGuard _accessGuard;

        public TopUpController(
            EcoBicycleContext context,
            IDevelopmentTopUpService developmentTopUpService,
            IDevelopmentTopUpAccessGuard accessGuard)
        {
            _context = context;
            _developmentTopUpService = developmentTopUpService;
            _accessGuard = accessGuard;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (!_accessGuard.IsAllowed())
                return NotFound();

            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return NotFound();

            var wallet = await _context.ViDienTus.AsNoTracking()
                .FirstOrDefaultAsync(v => v.IdTaiKhoan == accountId);
            if (wallet == null)
                return NotFound();

            return View(new TopUpViewModel { WalletBalance = wallet.SoDuKhaDung });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(TopUpViewModel model)
        {
            if (!_accessGuard.IsAllowed())
                return NotFound();

            var accountId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(accountId))
                return NotFound();

            if (!ModelState.IsValid)
            {
                await SetCurrentBalanceAsync(model, accountId);
                return View(model);
            }

            try
            {
                var wallet = await _developmentTopUpService.SimulateTopUpAsync(accountId, model.Amount);
                return View(new TopUpViewModel
                {
                    Amount = model.Amount,
                    WalletBalance = wallet.SoDuKhaDung,
                    WasSimulated = true
                });
            }
            catch (ArgumentException)
            {
                ModelState.AddModelError(nameof(model.Amount), "Enter a positive whole-VND amount.");
            }
            catch (InvalidOperationException)
            {
                return NotFound();
            }

            await SetCurrentBalanceAsync(model, accountId);
            return View(model);
        }

        private async Task SetCurrentBalanceAsync(TopUpViewModel model, string accountId)
        {
            model.WalletBalance = await _context.ViDienTus.AsNoTracking()
                .Where(v => v.IdTaiKhoan == accountId)
                .Select(v => v.SoDuKhaDung)
                .FirstOrDefaultAsync();
        }
    }
}
