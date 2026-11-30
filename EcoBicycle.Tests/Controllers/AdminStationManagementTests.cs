using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using EcoBicycle.Controllers;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.Tests;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Controllers
{
    public class AdminStationManagementTests
    {
        [Fact]
        public async Task Stations_ShowsEveryStationAndCountsAllAssignedBicycles()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.AddRange(
                MakeStation("active-station", "Active", "ACTIVE", 3),
                MakeStation("inactive-station", "Inactive", "INACTIVE", 2));
            context.XeDaps.AddRange(
                MakeBike("available-bike", "active-station", "AVAILABLE"),
                MakeBike("rented-bike", "active-station", "RENTED"),
                MakeBike("inactive-bike", "inactive-station", "RENTED"));
            await context.SaveChangesAsync();
            var controller = CreateController(context);

            var result = Assert.IsType<ViewResult>(await controller.Stations());
            var stations = Assert.IsAssignableFrom<IEnumerable<AdminStationListItemViewModel>>(result.Model).ToList();

            Assert.Equal(2, stations.Count);
            Assert.Equal(2, stations.Single(s => s.IdTram == "active-station").SoXe);
            Assert.Equal("INACTIVE", stations.Single(s => s.IdTram == "inactive-station").TrangThai);
        }

        [Fact]
        public async Task CreateStation_CreatesActiveStation()
        {
            using var context = TestContextFactory.CreateContext();
            var controller = CreateController(context);

            var result = await controller.CreateStation(new AdminStationViewModel
            {
                TenTram = "  Trạm mới  ", DiaChi = "  Địa chỉ  ", SucChua = 0
            });

            Assert.IsType<RedirectToActionResult>(result);
            var station = Assert.Single(context.TramXes);
            Assert.NotEqual(string.Empty, station.IdTram);
            Assert.Equal("Trạm mới", station.TenTram);
            Assert.Equal("Địa chỉ", station.DiaChi);
            Assert.Equal(0, station.SucChua);
            Assert.Equal("ACTIVE", station.TrangThai);
        }

        [Fact]
        public async Task CreateStation_InvalidModelDoesNotPersist()
        {
            using var context = TestContextFactory.CreateContext();
            var model = new AdminStationViewModel { TenTram = "", DiaChi = "Address", SucChua = -1 };
            var validationResults = new List<ValidationResult>();
            Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), validationResults, true));
            var controller = CreateController(context);
            controller.ModelState.AddModelError(nameof(model.TenTram), "Invalid station name.");

            var result = Assert.IsType<ViewResult>(await controller.CreateStation(model));

            Assert.Same(model, result.Model);
            Assert.Empty(context.TramXes);
        }

        [Fact]
        public async Task EditStation_UpdatesDetailsAndAllowsCapacityAtCurrentBikeCount()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.Add(MakeStation("edit-station", "Before", "ACTIVE", 5));
            context.XeDaps.AddRange(
                MakeBike("edit-bike-1", "edit-station", "AVAILABLE"),
                MakeBike("edit-bike-2", "edit-station", "RENTED"));
            await context.SaveChangesAsync();
            var controller = CreateController(context);

            var result = await controller.EditStation(new AdminStationViewModel
            {
                IdTram = "edit-station", TenTram = "After", DiaChi = "New address", SucChua = 2
            });

            Assert.IsType<RedirectToActionResult>(result);
            var station = await context.TramXes.FindAsync("edit-station");
            Assert.Equal("After", station!.TenTram);
            Assert.Equal("New address", station.DiaChi);
            Assert.Equal(2, station.SucChua);
        }

        [Fact]
        public async Task EditStation_RejectsCapacityBelowAllAssignedBicycles()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.Add(MakeStation("full-station", "Full", "ACTIVE", 5));
            context.XeDaps.AddRange(
                MakeBike("full-bike-1", "full-station", "AVAILABLE"),
                MakeBike("full-bike-2", "full-station", "RENTED"));
            await context.SaveChangesAsync();
            var controller = CreateController(context);
            var model = new AdminStationViewModel
            {
                IdTram = "full-station", TenTram = "Changed", DiaChi = "Changed address", SucChua = 1
            };

            var result = Assert.IsType<ViewResult>(await controller.EditStation(model));

            Assert.Same(model, result.Model);
            Assert.Equal(2, model.SoXeHienTai);
            Assert.Contains(controller.ModelState[nameof(model.SucChua)]!.Errors,
                error => error.ErrorMessage.Contains("2"));
            var station = await context.TramXes.FindAsync("full-station");
            Assert.Equal("Full", station!.TenTram);
            Assert.Equal(5, station.SucChua);
        }

        [Fact]
        public async Task ActivateAndDeactivateStation_UseExistingStatusValuesAndExplainDeactivation()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.Add(MakeStation("status-station", "Station", "INACTIVE", 2));
            await context.SaveChangesAsync();
            var controller = CreateController(context);

            Assert.IsType<RedirectToActionResult>(await controller.ActivateStation("status-station"));
            Assert.Equal("ACTIVE", (await context.TramXes.FindAsync("status-station"))!.TrangThai);

            Assert.IsType<RedirectToActionResult>(await controller.DeactivateStation("status-station"));
            Assert.Equal("INACTIVE", (await context.TramXes.FindAsync("status-station"))!.TrangThai);
            Assert.Contains("lượt thuê hiện có vẫn có thể được trả", controller.TempData["SuccessMessage"]!.ToString());
            Assert.Contains("không thể thuê", controller.TempData["SuccessMessage"]!.ToString());
        }

        [Fact]
        public async Task CreateBicycle_RejectsInactiveStation()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.Add(MakeStation("inactive-for-bike", "Inactive", "INACTIVE", 5));
            await context.SaveChangesAsync();
            var controller = CreateController(context);

            var result = Assert.IsType<ViewResult>(await controller.CreateBicycle(new AdminCreateBicycleViewModel
            {
                TenXe = "New bike", IdTram = "inactive-for-bike"
            }));

            Assert.Empty(context.XeDaps);
            Assert.Contains(controller.ModelState[nameof(AdminCreateBicycleViewModel.IdTram)]!.Errors,
                error => error.ErrorMessage.Contains("not available"));
            Assert.Empty(Assert.IsType<AdminCreateBicycleViewModel>(result.Model).Stations);
        }

        [Fact]
        public async Task BicycleStatusActions_AllowOnlySupportedTransitions()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.Add(MakeStation("bike-status-station", "Station", "ACTIVE", 5));
            context.XeDaps.AddRange(
                MakeBike("status-available", "bike-status-station", "AVAILABLE"),
                MakeBike("status-available-suspend", "bike-status-station", "AVAILABLE"),
                MakeBike("status-broken", "bike-status-station", "BROKEN"),
                MakeBike("status-suspended", "bike-status-station", "SUSPENDED"));
            await context.SaveChangesAsync();
            var controller = CreateController(context);

            Assert.IsType<RedirectToActionResult>(await controller.MarkBicycleBroken("status-available"));
            Assert.Equal("BROKEN", await context.XeDaps.AsNoTracking().Where(b => b.IdXe == "status-available").Select(b => b.TrangThai).SingleAsync());

            Assert.IsType<RedirectToActionResult>(await controller.SuspendBicycle("status-available-suspend"));
            Assert.Equal("SUSPENDED", await context.XeDaps.AsNoTracking().Where(b => b.IdXe == "status-available-suspend").Select(b => b.TrangThai).SingleAsync());

            Assert.IsType<RedirectToActionResult>(await controller.SuspendBicycle("status-available"));
            Assert.Equal("BROKEN", await context.XeDaps.AsNoTracking().Where(b => b.IdXe == "status-available").Select(b => b.TrangThai).SingleAsync());
            Assert.Contains("chuyển trạng thái", controller.TempData["ErrorMessage"]!.ToString());

            Assert.IsType<RedirectToActionResult>(await controller.RestoreBicycle("status-broken"));
            Assert.IsType<RedirectToActionResult>(await controller.RestoreBicycle("status-suspended"));
            Assert.Equal("AVAILABLE", await context.XeDaps.AsNoTracking().Where(b => b.IdXe == "status-broken").Select(b => b.TrangThai).SingleAsync());
            Assert.Equal("AVAILABLE", await context.XeDaps.AsNoTracking().Where(b => b.IdXe == "status-suspended").Select(b => b.TrangThai).SingleAsync());
        }

        [Fact]
        public async Task BicycleStatusAction_RejectsBicycleWithActiveRental()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.Add(MakeStation("active-rental-station", "Station", "ACTIVE", 5));
            context.XeDaps.Add(MakeBike("active-rental-bike", "active-rental-station", "AVAILABLE"));
            context.ChinhSachGiaThues.Add(new ChinhSachGiaThue
            {
                IdChinhSach = "active-rental-policy", DonGiaGio = 10000m, NgayBatDau = DateTime.UtcNow.AddDays(-1)
            });
            context.TaiKhoans.Add(new TaiKhoan
            {
                IdTaiKhoan = "active-rental-customer", HoTen = "Customer", Email = "customer@example.com",
                MatKhauMaHoa = "hash", SoDienThoai = "0123456789", VaiTro = "CUSTOMER", TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
            context.PhieuThues.Add(new PhieuThue
            {
                IdPhieuThue = "active-rental-record", IdTaiKhoan = "active-rental-customer", IdXe = "active-rental-bike",
                IdChinhSach = "active-rental-policy", IdTramNhan = "active-rental-station", ThoiGianBatDau = DateTime.UtcNow,
                DonGiaApDung = 10000m, TrangThai = "ACTIVE"
            });
            await context.SaveChangesAsync();
            var controller = CreateController(context);

            Assert.IsType<RedirectToActionResult>(await controller.MarkBicycleBroken("active-rental-bike"));

            Assert.Equal("AVAILABLE", await context.XeDaps.AsNoTracking().Where(b => b.IdXe == "active-rental-bike").Select(b => b.TrangThai).SingleAsync());
            Assert.Contains("lượt thuê hoạt động", controller.TempData["ErrorMessage"]!.ToString());
        }

        [Fact]
        public void StationManagementRequiresAdminAndPostActionsRequireAntiForgery()
        {
            Assert.Contains(typeof(AdminController).GetCustomAttributes<AuthorizeAttribute>(),
                attribute => attribute.Roles == "ADMIN");

            foreach (var action in new[]
                     {
                         "CreateStation", "EditStation", "ActivateStation", "DeactivateStation",
                         "MarkBicycleBroken", "SuspendBicycle", "RestoreBicycle"
                     })
            {
                var post = typeof(AdminController).GetMethods()
                    .Single(method => method.Name == action && method.GetCustomAttribute<HttpPostAttribute>() != null);
                Assert.NotNull(post.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            }
        }

        private static AdminController CreateController(EcoBicycle.Data.EcoBicycleContext context)
        {
            var controller = new AdminController(context, new BicycleQrCodeService())
            {
                ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            controller.TempData = new TempDataDictionary(controller.HttpContext, Mock.Of<ITempDataProvider>());
            return controller;
        }

        private static TramXe MakeStation(string id, string name, string status, int capacity) => new()
        {
            IdTram = id, TenTram = name, DiaChi = "Address", TrangThai = status, SucChua = capacity
        };

        private static XeDap MakeBike(string id, string stationId, string status) => new()
        {
            IdXe = id, IdTram = stationId, MaQr = $"QR-{id}", TenXe = id, TrangThai = status
        };
    }
}
