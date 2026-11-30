using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using EcoBicycle.Data;
using EcoBicycle.Services;
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<EcoBicycleContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Server=(localdb)\\MSSQLLocalDB;Database=EcoBicycleDb;Trusted_Connection=True;MultipleActiveResultSets=true"));
builder.Services.Configure<EcoBicycle.Configuration.BankTransferOptions>(
    builder.Configuration.GetSection(EcoBicycle.Configuration.BankTransferOptions.SectionName));
builder.Services.AddSingleton<Microsoft.AspNetCore.Identity.IPasswordHasher<EcoBicycle.Models.TaiKhoan>, Microsoft.AspNetCore.Identity.PasswordHasher<EcoBicycle.Models.TaiKhoan>>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.Cookie.Name = "EcoBicycle.Auth";
        options.ExpireTimeSpan = System.TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();
builder.Services.AddScoped<EcoBicycle.Services.IAuthService, EcoBicycle.Services.AuthService>();
builder.Services.AddScoped<EcoBicycle.Services.IStationService, EcoBicycle.Services.StationService>();
builder.Services.AddScoped<EcoBicycle.Services.IRentalService, EcoBicycle.Services.RentalService>();
builder.Services.AddSingleton<EcoBicycle.Services.IBicycleQrCodeService, EcoBicycle.Services.BicycleQrCodeService>();
builder.Services.AddScoped<EcoBicycle.Services.IReturnService, EcoBicycle.Services.ReturnService>();
builder.Services.AddScoped<EcoBicycle.Services.ITopUpService, EcoBicycle.Services.TopUpService>();
builder.Services.AddScoped<EcoBicycle.Services.IDevelopmentTopUpAccessGuard, EcoBicycle.Services.DevelopmentTopUpAccessGuard>();
builder.Services.AddScoped<EcoBicycle.Services.IDevelopmentTopUpService, EcoBicycle.Services.DevelopmentTopUpService>();
builder.Services.AddScoped<EcoBicycle.Services.IBankTransferRequestService, EcoBicycle.Services.BankTransferRequestService>();
builder.Services.AddScoped<EcoBicycle.Services.IBankTransferEvidenceStore, EcoBicycle.Services.LocalBankTransferEvidenceStore>();
builder.Services.AddSingleton<EcoBicycle.Utilities.IClock, EcoBicycle.Utilities.SystemClock>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/TopUp"))
    {
        var accessGuard = context.RequestServices.GetRequiredService<EcoBicycle.Services.IDevelopmentTopUpAccessGuard>();
        if (!accessGuard.IsAllowed() ||
            context.User.Identity?.IsAuthenticated != true ||
            !context.User.IsInRole("CUSTOMER"))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
    }

    await next();
});
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();

public partial class Program { }
