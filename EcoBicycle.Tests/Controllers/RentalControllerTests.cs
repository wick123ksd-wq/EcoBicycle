using System;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Controllers;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Controllers
{
    public class RentalControllerTests
    {
        [Fact]
        public async Task RentFromQr_UsesAuthenticatedAccountClaimAndReturnsRentalDetails()
        {
            var rentalService = new Mock<IRentalService>();
            rentalService.Setup(s => s.RentBikeByQrAsync("claim-customer", "QR-TEST-1"))
                .ReturnsAsync(new PhieuThue
                {
                    IdPhieuThue = "rental1", IdTaiKhoan = "claim-customer", IdXe = "bike1",
                    TrangThai = "ACTIVE", ThoiGianBatDau = DateTime.UtcNow, DonGiaApDung = 50000m
                });
            var controller = CreateController(rentalService);

            var result = await controller.RentFromQr(new RentalQrViewModel { QrToken = "QR-TEST-1" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Result", view.ViewName);
            Assert.Equal("rental1", Assert.IsType<RentalResultViewModel>(view.Model).RentalId);
            rentalService.Verify(s => s.RentBikeByQrAsync("claim-customer", "QR-TEST-1"), Times.Once);
            Assert.Null(typeof(RentalQrViewModel).GetProperty("AccountId"));
        }

        [Fact]
        public async Task PreviewQr_ResolvesSubmittedTokenOnServerAndShowsConfirmation()
        {
            var rentalService = new Mock<IRentalService>();
            rentalService.Setup(s => s.GetBikeByQrAsync("QR-TEST-2"))
                .ReturnsAsync(new RentalBikeQrInfo
                {
                    BikeName = "Bike 2", StationName = "Active Station",
                    BikeStatus = "AVAILABLE", StationStatus = "ACTIVE", CurrentHourlyPrice = 65000m
                });
            var controller = CreateController(rentalService);

            var result = await controller.PreviewQr(new RentalQrViewModel { QrToken = "QR-TEST-2" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Confirm", view.ViewName);
            var model = Assert.IsType<RentalQrViewModel>(view.Model);
            Assert.Equal("Bike 2", model.BikeName);
            Assert.Equal(65000m, model.CurrentHourlyPrice);
            Assert.True(model.CanConfirm);
            rentalService.Verify(s => s.GetBikeByQrAsync("QR-TEST-2"), Times.Once);
        }

        [Fact]
        public async Task PreviewQr_InvalidTokenReturnsScannerWithoutBikeDetails()
        {
            var rentalService = new Mock<IRentalService>();
            rentalService.Setup(s => s.GetBikeByQrAsync("invalid-token"))
                .ReturnsAsync((RentalBikeQrInfo?)null);
            var controller = CreateController(rentalService);

            var result = await controller.PreviewQr(new RentalQrViewModel { QrToken = "invalid-token" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Scan", view.ViewName);
            Assert.NotEmpty(controller.ModelState[string.Empty]!.Errors);
        }

        [Fact]
        public async Task RentFromQr_HidesServiceExceptionDetails()
        {
            var rentalService = new Mock<IRentalService>();
            rentalService.Setup(s => s.RentBikeByQrAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException("internal database details"));
            rentalService.Setup(s => s.GetBikeByQrAsync("QR-TEST-3"))
                .ReturnsAsync(new RentalBikeQrInfo
                {
                    BikeName = "Bike", StationName = "Station", BikeStatus = "AVAILABLE", StationStatus = "ACTIVE"
                });
            var controller = CreateController(rentalService);

            var result = await controller.RentFromQr(new RentalQrViewModel { QrToken = "QR-TEST-3" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Confirm", view.ViewName);
            Assert.DoesNotContain("internal database details", controller.ModelState[string.Empty]!.Errors[0].ErrorMessage);
        }

        [Fact]
        public void RentalActionsRequireCustomerAndAntiForgeryOnPosts()
        {
            Assert.Contains(typeof(RentalController).GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "CUSTOMER");
            Assert.NotNull(typeof(RentalController).GetMethod(nameof(RentalController.PreviewQr))
                ?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            Assert.NotNull(typeof(RentalController).GetMethod(nameof(RentalController.RentFromQr))
                ?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }

        private static RentalController CreateController(Mock<IRentalService> rentalService)
        {
            return new RentalController(rentalService.Object, NullLogger<RentalController>.Instance)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim(ClaimTypes.NameIdentifier, "claim-customer"),
                            new Claim(ClaimTypes.Role, "CUSTOMER")
                        }, "test"))
                    }
                }
            };
        }
    }
}
