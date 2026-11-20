using System.Threading.Tasks;
using EcoBicycle.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Services
{
    public interface IAuthService
    {
        Task<TaiKhoan?> ValidateCredentialsAsync(string email, string password);
        Task SignInAsync(HttpContext httpContext, TaiKhoan account, bool isPersistent);
        Task SignOutAsync(HttpContext httpContext);
        Task<bool> RegisterAsync(TaiKhoan account, string password);
        Task<TaiKhoan?> FindByEmailAsync(string email);
    }

    public class AuthService : IAuthService
    {
        private readonly EcoBicycle.Data.EcoBicycleContext _context;
        private readonly IPasswordHasher<TaiKhoan> _passwordHasher;

        public AuthService(EcoBicycle.Data.EcoBicycleContext context, IPasswordHasher<TaiKhoan> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
        }

        public async Task<TaiKhoan?> ValidateCredentialsAsync(string email, string password)
        {
            var account = await _context.TaiKhoans.FirstOrDefaultAsync(a => a.Email == email && a.TrangThai == "ACTIVE");
            if (account == null) return null;
            var verificationResult = _passwordHasher.VerifyHashedPassword(account, account.MatKhauMaHoa, password);
            return verificationResult == PasswordVerificationResult.Success ? account : null;
        }

        public async Task SignInAsync(HttpContext httpContext, TaiKhoan account, bool isPersistent)
        {
            var claims = new[]
            {
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.NameIdentifier, account.IdTaiKhoan),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Name, account.HoTen),
                new System.Security.Claims.Claim(System.Security.Claims.ClaimTypes.Role, account.VaiTro)
            };
            var claimsIdentity = new System.Security.Claims.ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties
            {
                IsPersistent = isPersistent,
                ExpiresUtc = System.DateTimeOffset.UtcNow.AddHours(8) // reasonable session length
            };
            await httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new System.Security.Claims.ClaimsPrincipal(claimsIdentity), authProperties);
        }

        public async Task SignOutAsync(HttpContext httpContext)
        {
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        public async Task<bool> RegisterAsync(TaiKhoan account, string password)
        {
            // Trim and normalize email for case‑insensitive uniqueness
            account.Email = account.Email?.Trim().ToLowerInvariant();
            // Ensure email uniqueness (case‑insensitive)
            var exists = await _context.TaiKhoans.AnyAsync(a => a.Email == account.Email);
            if (exists) return false;

            // Hash password
            account.MatKhauMaHoa = _passwordHasher.HashPassword(account, password);

            // Set defaults
            account.VaiTro = "CUSTOMER"; // default role
            account.TrangThai = "ACTIVE";
            account.NgayTao = System.DateTime.UtcNow;

            // Begin transaction to create both account and wallet atomically
            await using var transaction = await _context.Database.BeginTransactionAsync();
            await _context.TaiKhoans.AddAsync(account);

            // Create associated wallet with zero balance
            var wallet = new ViDienTu
            {
                IdVi = System.Guid.NewGuid().ToString(),
                IdTaiKhoan = account.IdTaiKhoan,
                SoDuKhaDung = 0,
                NgayCapNhat = System.DateTime.UtcNow
            };
            await _context.ViDienTus.AddAsync(wallet);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return true;
        }

        public async Task<TaiKhoan?> FindByEmailAsync(string email)
        {
            return await _context.TaiKhoans.FirstOrDefaultAsync(a => a.Email == email);
        }
    }
}
