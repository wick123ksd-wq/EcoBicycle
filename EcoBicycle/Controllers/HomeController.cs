using System.Diagnostics;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EcoBicycle.Models;
using EcoBicycle.ViewModels;

namespace EcoBicycle.Controllers;

public class HomeController : Controller
{
    private readonly EcoBicycleContext _context;

    public HomeController(EcoBicycleContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("CUSTOMER"))
        {
            var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(customerId))
                return Forbid();

            var walletBalance = await _context.ViDienTus.AsNoTracking()
                .Where(wallet => wallet.IdTaiKhoan == customerId)
                .Select(wallet => (decimal?)wallet.SoDuKhaDung)
                .SingleOrDefaultAsync();

            var outstandingDebt = await _context.KhoanNos.AsNoTracking()
                .Where(debt => debt.IdTaiKhoan == customerId && debt.SoTienConLai > 0)
                .SumAsync(debt => (decimal?)debt.SoTienConLai) ?? 0m;

            var activeRental = await _context.PhieuThues.AsNoTracking()
                .Where(rental => rental.IdTaiKhoan == customerId && rental.TrangThai == "ACTIVE")
                .OrderByDescending(rental => rental.ThoiGianBatDau)
                .Select(rental => new CustomerHomeActiveRentalViewModel
                {
                    RentalId = rental.IdPhieuThue,
                    BicycleName = rental.XeDap.TenXe,
                    StartTimeUtc = rental.ThoiGianBatDau,
                    SavedHourlyPrice = rental.DonGiaApDung,
                    Status = rental.TrangThai
                })
                .FirstOrDefaultAsync();

            var stations = await _context.TramXes.AsNoTracking()
                .Where(station => station.TrangThai == "ACTIVE")
                .Select(station => new
                {
                    station.IdTram,
                    station.TenTram,
                    station.DiaChi,
                    station.SucChua,
                    AssignedBicycleCount = station.XeDaps.Count,
                    AvailableBikeCount = station.XeDaps.Count(bicycle => bicycle.TrangThai == "AVAILABLE")
                })
                .OrderByDescending(station => station.AvailableBikeCount)
                .ThenBy(station => station.TenTram)
                .ToListAsync();

            var station = stations.FirstOrDefault(candidate => candidate.AvailableBikeCount > 0)
                          ?? stations.FirstOrDefault();

            return View(new CustomerHomeDashboardViewModel
            {
                CustomerName = User.FindFirstValue(ClaimTypes.Name) ?? string.Empty,
                WalletBalance = walletBalance,
                OutstandingDebt = outstandingDebt,
                ActiveRental = activeRental,
                Station = station == null ? null : new CustomerHomeStationViewModel
                {
                    IdTram = station.IdTram,
                    TenTram = station.TenTram,
                    DiaChi = station.DiaChi,
                    AvailableBikeCount = station.AvailableBikeCount,
                    FreeDockingSlotCount = Math.Max(0, station.SucChua - station.AssignedBicycleCount)
                }
            });
        }

        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
