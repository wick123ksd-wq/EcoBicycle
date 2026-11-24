using System.Threading.Tasks;
using EcoBicycle.Controllers;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Controllers
{
    public class AccountControllerTests
    {
        [Fact]
        public async Task Login_AdminWithoutLocalReturnUrl_GoesToAdminDashboard()
        {
            var controller = CreateController("ADMIN");

            var result = await controller.Login(new LoginViewModel
            {
                Email = "admin@example.com",
                Password = "password"
            });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Admin", redirect.ControllerName);
        }

        [Fact]
        public async Task Login_CustomerWithoutLocalReturnUrl_StillGoesToStations()
        {
            var controller = CreateController("CUSTOMER");

            var result = await controller.Login(new LoginViewModel
            {
                Email = "customer@example.com",
                Password = "password",
                ReturnUrl = "https://example.invalid/"
            });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Station", redirect.ControllerName);
        }

        [Fact]
        public async Task Login_AdminWithLocalReturnUrl_PreservesSafeReturnUrl()
        {
            var controller = CreateController("ADMIN");

            var result = await controller.Login(new LoginViewModel
            {
                Email = "admin@example.com",
                Password = "password",
                ReturnUrl = "/Admin/Bicycles"
            });

            var redirect = Assert.IsType<RedirectResult>(result);
            Assert.Equal("/Admin/Bicycles", redirect.Url);
        }

        private static AccountController CreateController(string role)
        {
            var account = new TaiKhoan { VaiTro = role };
            var authService = new Mock<IAuthService>();
            authService.Setup(service => service.ValidateCredentialsAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync(account);
            authService.Setup(service => service.SignInAsync(
                    It.IsAny<HttpContext>(), It.IsAny<TaiKhoan>(), It.IsAny<bool>()))
                .Returns(Task.CompletedTask);

            var httpContext = new DefaultHttpContext();
            var actionContext = new ActionContext(httpContext, new RouteData(), new ControllerActionDescriptor());
            var controller = new AccountController(authService.Object)
            {
                ControllerContext = new ControllerContext(actionContext),
                Url = new UrlHelper(actionContext)
            };

            return controller;
        }
    }
}
