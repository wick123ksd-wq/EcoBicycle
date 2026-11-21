using System.Linq;
using System.Reflection;
using System.Security.Claims;
using System.Threading.Tasks;
using EcoBicycle.Controllers;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Controllers
{
    public class TopUpControllerTests
    {
        [Fact]
        public async Task Index_PostUsesAuthenticatedAccountClaim()
        {
            using var context = TestContextFactory.CreateContext();
            var topUpService = new Mock<IDevelopmentTopUpService>();
            topUpService.Setup(s => s.SimulateTopUpAsync("claim-customer", 50000m))
                .ReturnsAsync(new ViDienTu { IdVi = "wallet1", IdTaiKhoan = "claim-customer", SoDuKhaDung = 50000m });
            var guard = new Mock<IDevelopmentTopUpAccessGuard>();
            guard.Setup(g => g.IsAllowed()).Returns(true);
            var controller = new TopUpController(context, topUpService.Object, guard.Object)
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

            var result = await controller.Index(new TopUpViewModel { Amount = 50000m });

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<TopUpViewModel>(view.Model);
            Assert.True(model.WasSimulated);
            Assert.Null(typeof(TopUpViewModel).GetProperty("AccountId"));
            topUpService.Verify(s => s.SimulateTopUpAsync("claim-customer", 50000m), Times.Once);
            Assert.Contains(typeof(TopUpController).GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "CUSTOMER");
            Assert.NotNull(typeof(TopUpController).GetMethod(nameof(TopUpController.Index), new[] { typeof(TopUpViewModel) })
                ?.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), inherit: true).SingleOrDefault());
        }

        [Fact]
        public async Task Index_PostReturnsNotFoundWhenDevelopmentGuardRejectsRequest()
        {
            using var context = TestContextFactory.CreateContext();
            var topUpService = new Mock<IDevelopmentTopUpService>();
            var guard = new Mock<IDevelopmentTopUpAccessGuard>();
            guard.Setup(g => g.IsAllowed()).Returns(false);
            var controller = new TopUpController(context, topUpService.Object, guard.Object);

            var result = await controller.Index(new TopUpViewModel { Amount = 50000m });

            Assert.IsType<NotFoundResult>(result);
            topUpService.Verify(s => s.SimulateTopUpAsync(It.IsAny<string>(), It.IsAny<decimal>()), Times.Never);
        }
    }
}
