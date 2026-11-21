using System;
using System.Linq;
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
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Controllers
{
    public class RentalControllerTests
    {
        [Fact]
        public async Task Rent_UsesAuthenticatedAccountClaimAndReturnsRentalDetails()
        {
            using var context = TestContextFactory.CreateContext();
            var rentalService = new Mock<IRentalService>();
            rentalService.Setup(s => s.RentBikeAsync("claim-customer", "bike1"))
                .ReturnsAsync(new PhieuThue
                {
                    IdPhieuThue = "rental1", IdTaiKhoan = "claim-customer", IdXe = "bike1",
                    TrangThai = "ACTIVE", ThoiGianBatDau = DateTime.UtcNow, DonGiaApDung = 50000m
                });
            var controller = CreateController(rentalService, context);

            var result = await controller.Rent(new RentalCreateViewModel { BikeId = "bike1" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Result", view.ViewName);
            var model = Assert.IsType<RentalResultViewModel>(view.Model);
            Assert.Equal("rental1", model.RentalId);
            rentalService.Verify(s => s.RentBikeAsync("claim-customer", "bike1"), Times.Once);
            Assert.Null(typeof(RentalCreateViewModel).GetProperty("AccountId"));
            Assert.NotNull(typeof(RentalController).GetMethod(nameof(RentalController.Rent))
                ?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            Assert.Contains(typeof(RentalController).GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "CUSTOMER");
        }

        [Fact]
        public async Task Rent_HidesServiceExceptionDetailsFromTheCustomer()
        {
            using var context = TestContextFactory.CreateContext();
            var rentalService = new Mock<IRentalService>();
            rentalService.Setup(s => s.RentBikeAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException("sensitive internal detail"));
            var controller = CreateController(rentalService, context);

            var result = await controller.Rent(new RentalCreateViewModel { BikeId = "missing-bike" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Create", view.ViewName);
            var error = Assert.Single(controller.ModelState[string.Empty]!.Errors).ErrorMessage;
            Assert.DoesNotContain("sensitive internal detail", error);
        }

        private static RentalController CreateController(Mock<IRentalService> rentalService, EcoBicycle.Data.EcoBicycleContext context)
        {
            var controller = new RentalController(rentalService.Object, context)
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
            return controller;
        }
    }
}
