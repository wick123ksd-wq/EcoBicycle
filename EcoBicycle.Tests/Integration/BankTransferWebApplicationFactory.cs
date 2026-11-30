using System.Security.Claims;
using System.Text.Encodings.Web;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Data.Sqlite;

namespace EcoBicycle.Tests.Integration;

internal sealed class BankTransferWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string CustomerAId = "http-customer-a";
    public const string CustomerBId = "http-customer-b";
    public const string AdminId = "http-admin";
    public const string CustomerARequestId = "http-request-a";
    public const string CustomerBRequestId = "http-request-b";
    public const string CustomerAEvidenceName = "http-evidence-a.png";
    public const string CustomerBEvidenceName = "http-evidence-b.png";
    public const string TestIdentityHeader = "X-EcoBicycle-Test-Identity";
    public const string AuthenticationScheme = "EcoBicycleIntegrationTest";

    private readonly SqliteConnection _connection;

    public BankTransferWebApplicationFactory()
    {
        _connection = new SqliteConnection($"Data Source=eco-http-tests-{Guid.NewGuid():N};Mode=Memory;Cache=Shared");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["BankTransfer:BankName"] = "Test Bank",
                ["BankTransfer:BeneficiaryName"] = "Eco Test Beneficiary",
                ["BankTransfer:AccountNumber"] = "TEST-ACCOUNT"
            }));

        builder.ConfigureTestServices(services =>
        {
            // Remove every production DbContext option configuration and its context/options
            // descriptors before registering the one shared SQLite test connection.
            services.RemoveAll<IDbContextOptionsConfiguration<EcoBicycleContext>>();
            services.RemoveAll<DbContextOptions<EcoBicycleContext>>();
            services.RemoveAll<EcoBicycleContext>();
            services.AddDbContext<EcoBicycleContext>(options => options.UseSqlite(_connection));

            services.RemoveAll<IBankTransferEvidenceStore>();
            services.AddSingleton<IBankTransferEvidenceStore, IntegrationEvidenceStore>();

            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = AuthenticationScheme;
                    options.DefaultChallengeScheme = AuthenticationScheme;
                    options.DefaultForbidScheme = AuthenticationScheme;
                })
                .AddScheme<AuthenticationSchemeOptions, IntegrationTestAuthenticationHandler>(AuthenticationScheme, _ => { });
        });
    }

    public async Task InitializeDatabaseAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
        if (context.Database.ProviderName != "Microsoft.EntityFrameworkCore.Sqlite")
            throw new InvalidOperationException($"Expected isolated SQLite provider, found '{context.Database.ProviderName}'.");

        await context.Database.EnsureCreatedAsync();
        await SeedAsync(context);
    }

    public async Task AssertSqliteProviderAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
        if (context.Database.ProviderName != "Microsoft.EntityFrameworkCore.Sqlite")
            throw new InvalidOperationException($"HTTP integration host is not using SQLite: '{context.Database.ProviderName}'.");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }

    private static async Task SeedAsync(EcoBicycleContext context)
    {
        var now = DateTime.UtcNow;
        context.TaiKhoans.AddRange(
            MakeAccount(CustomerAId, "http-a@example.test", "CUSTOMER"),
            MakeAccount(CustomerBId, "http-b@example.test", "CUSTOMER"),
            MakeAccount(AdminId, "http-admin@example.test", "ADMIN"));
        context.ViDienTus.AddRange(
            new ViDienTu { IdVi = "http-wallet-a", IdTaiKhoan = CustomerAId, SoDuKhaDung = 40000m, NgayCapNhat = now },
            new ViDienTu { IdVi = "http-wallet-b", IdTaiKhoan = CustomerBId, SoDuKhaDung = 90000m, NgayCapNhat = now });
        context.TramXes.Add(new TramXe
        {
            IdTram = "http-station", TenTram = "HTTP Test Station", DiaChi = "Test only", SucChua = 2, TrangThai = "ACTIVE"
        });
        context.XeDaps.AddRange(
            new XeDap { IdXe = "http-bike-a", IdTram = "http-station", MaQr = "HTTP-A-QR", TenXe = "HTTP Bike A", TrangThai = "RENTED" },
            new XeDap { IdXe = "http-bike-b", IdTram = "http-station", MaQr = "HTTP-B-QR", TenXe = "HTTP Bike B", TrangThai = "RENTED" });
        context.ChinhSachGiaThues.Add(new ChinhSachGiaThue
        {
            IdChinhSach = "http-policy", DonGiaGio = 10000m, NgayBatDau = now.AddDays(-1)
        });
        context.PhieuThues.AddRange(
            MakeRental("http-rental-a", CustomerAId, "http-bike-a", now),
            MakeRental("http-rental-b", CustomerBId, "http-bike-b", now));
        context.KhoanNos.AddRange(
            MakeDebt("http-debt-a", CustomerAId, "http-rental-a", now.AddMinutes(-2)),
            MakeDebt("http-debt-b", CustomerBId, "http-rental-b", now.AddMinutes(-1)));
        context.GiaoDichVis.AddRange(
            new GiaoDichVi { IdGiaoDich = "http-ledger-a", IdVi = "http-wallet-a", SoTien = 1000m, LoaiGiaoDich = "TOPUP", TrangThai = "COMPLETED", ThoiGianTao = now.AddHours(-2) },
            new GiaoDichVi { IdGiaoDich = "http-ledger-b", IdVi = "http-wallet-b", SoTien = 2000m, LoaiGiaoDich = "TOPUP", TrangThai = "COMPLETED", ThoiGianTao = now.AddHours(-1) });
        context.YeuCauNapTiens.AddRange(
            MakeRequest(CustomerARequestId, CustomerAId, "ECO-HTTP-CUSTOMER-A", CustomerAEvidenceName, now.AddMinutes(-2)),
            MakeRequest(CustomerBRequestId, CustomerBId, "ECO-HTTP-CUSTOMER-B", CustomerBEvidenceName, now.AddMinutes(-1)));

        await context.SaveChangesAsync();
    }

    private static TaiKhoan MakeAccount(string id, string email, string role) => new()
    {
        IdTaiKhoan = id,
        HoTen = id,
        Email = email,
        MatKhauMaHoa = "integration-test-hash",
        SoDienThoai = "0123456789",
        VaiTro = role,
        TrangThai = "ACTIVE",
        NgayTao = DateTime.UtcNow
    };

    private static PhieuThue MakeRental(string id, string accountId, string bikeId, DateTime now) => new()
    {
        IdPhieuThue = id,
        IdTaiKhoan = accountId,
        IdXe = bikeId,
        IdChinhSach = "http-policy",
        IdTramNhan = "http-station",
        ThoiGianBatDau = now.AddDays(-1),
        DonGiaApDung = 10000m,
        TrangThai = "COMPLETED"
    };

    private static KhoanNo MakeDebt(string id, string accountId, string rentalId, DateTime createdAt) => new()
    {
        IdKhoanNo = id,
        IdTaiKhoan = accountId,
        IdPhieuThue = rentalId,
        SoTienBanDau = 5000m,
        SoTienConLai = 3000m,
        TrangThai = "PARTIALLY_PAID",
        NgayTao = createdAt
    };

    private static YeuCauNapTien MakeRequest(string id, string accountId, string reference, string evidence, DateTime createdAt) => new()
    {
        IdYeuCauNapTien = id,
        IdTaiKhoan = accountId,
        SoTien = 12000m,
        MaChuyenKhoan = reference,
        TenTepBienLai = evidence,
        TrangThai = "PENDING",
        NgayTao = createdAt
    };
}

internal sealed class IntegrationTestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public IntegrationTestAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identityKey = Request.Headers[BankTransferWebApplicationFactory.TestIdentityHeader].ToString();
        var (id, role) = identityKey switch
        {
            "customer-a" => (BankTransferWebApplicationFactory.CustomerAId, "CUSTOMER"),
            "customer-b" => (BankTransferWebApplicationFactory.CustomerBId, "CUSTOMER"),
            "admin" => (BankTransferWebApplicationFactory.AdminId, "ADMIN"),
            _ => (null, null)
        };

        if (id == null || role == null)
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, id),
            new Claim(ClaimTypes.Name, id),
            new Claim(ClaimTypes.Role, role)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        var ticket = new AuthenticationTicket(principal, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

internal sealed class IntegrationEvidenceStore : IBankTransferEvidenceStore
{
    public static readonly byte[] EvidenceBytes = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31];

    public Task<string> SaveAsync(IFormFile file) => Task.FromResult(Guid.NewGuid().ToString("N") + ".pdf");

    public Task<Stream?> OpenReadAsync(string storedFileName) =>
        Task.FromResult<Stream?>(new MemoryStream(EvidenceBytes, writable: false));

    public Task DeleteAsync(string? storedFileName) => Task.CompletedTask;

    public string GetContentType(string storedFileName) => "application/pdf";
}
