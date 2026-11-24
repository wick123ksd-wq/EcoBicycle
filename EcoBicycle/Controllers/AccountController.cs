using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using EcoBicycle.Services;
using EcoBicycle.Models;
using EcoBicycle.ViewModels;

namespace EcoBicycle.Controllers
{
    public class AccountController : Controller
    {
        private readonly IAuthService _authService;

        public AccountController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            var vm = new LoginViewModel { ReturnUrl = returnUrl };
            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var account = await _authService.ValidateCredentialsAsync(model.Email, model.Password);
            if (account == null)
            {
                model.Errors.Add("Invalid email or password.");
                return View(model);
            }

            await _authService.SignInAsync(HttpContext, account, model.RememberMe);
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            var defaultController = account.VaiTro switch
            {
                "CUSTOMER" => "Station",
                "ADMIN" => "Admin",
                _ => "Home"
            };

            return RedirectToAction("Index", defaultController);
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View(new RegisterViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [AllowAnonymous]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var account = new TaiKhoan
            {
                IdTaiKhoan = System.Guid.NewGuid().ToString(),
                HoTen = model.FullName,
                Email = model.Email,
                SoDienThoai = model.SoDienThoai,
                // MatKhauMaHoa will be set inside AuthService
                // VaiTro, TrangThai set by AuthService
                NgayTao = System.DateTime.UtcNow
            };

            var success = await _authService.RegisterAsync(account, model.Password);
            if (!success)
            {
                model.Errors.Add("Email is already in use.");
                return View(model);
            }

            // Auto sign‑in after registration
            var createdAccount = await _authService.FindByEmailAsync(account.Email);
            if (createdAccount != null)
                await _authService.SignInAsync(HttpContext, createdAccount, false);

            return RedirectToAction("Index", "Station");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _authService.SignOutAsync(HttpContext);
            return RedirectToAction("Login", "Account");
        }
    }
}
