using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Controllers;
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
    public class ReturnControllerTests
    {
        [Fact]
        public async Task Return_UsesClaimCustomerIdAndHidesForeignRental()
        {
            using var context = TestContextFactory.CreateContext();
            var returnService = new Mock<IReturnService>();
            returnService.Setup(s => s.ReturnBikeAsync("foreign-rental", "claim-customer"))
                .ThrowsAsync(new System.ArgumentException("Rental record not found."));
            var controller = new ReturnController(context, returnService.Object)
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

            var result = await controller.Return(new ReturnRequestViewModel { RentalId = "foreign-rental" });

            Assert.IsType<NotFoundResult>(result);
            returnService.Verify(s => s.ReturnBikeAsync("foreign-rental", "claim-customer"), Times.Once);
            Assert.Null(typeof(ReturnRequestViewModel).GetProperty("AccountId"));
            Assert.Contains(typeof(ReturnController).GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "CUSTOMER");
            var postAction = typeof(ReturnController).GetMethod(nameof(ReturnController.Return));
            Assert.NotNull(postAction?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }

        [Fact]
        public async Task Return_DoesNotExposeServiceExceptionDetails()
        {
            using var context = TestContextFactory.CreateContext();
            var returnService = new Mock<IReturnService>();
            returnService.Setup(s => s.ReturnBikeAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ThrowsAsync(new System.InvalidOperationException("internal database detail"));
            var controller = new ReturnController(context, returnService.Object)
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

            var result = await controller.Return(new ReturnRequestViewModel { RentalId = "rental1" });

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal("Index", view.ViewName);
            Assert.Equal("This rental could not be returned. It may already have been returned or may need assistance.",
                Assert.IsType<ReturnIndexViewModel>(view.Model).ErrorMessage);
        }
    }
}
