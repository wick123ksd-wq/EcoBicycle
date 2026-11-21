using System;
using System.Net;
using EcoBicycle.Data;
using EcoBicycle.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public class DevelopmentTopUpAccessGuardTests
    {
        [Fact]
        public void Guard_RequiresDevelopmentOptInLocalRequestAndExactLocalDbTarget()
        {
            var previousValue = Environment.GetEnvironmentVariable("DevelopmentTestTopUp__Enabled");
            try
            {
                var options = new DbContextOptionsBuilder<EcoBicycleContext>()
                    .UseSqlServer(@"Server=(localdb)\MSSQLLocalDB;Database=EcoBicycleDb;Trusted_Connection=True")
                    .Options;
                using var context = new EcoBicycleContext(options);
                var httpContext = new DefaultHttpContext();
                httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
                var accessor = new HttpContextAccessor { HttpContext = httpContext };
                var environment = new TestHostEnvironment { EnvironmentName = Environments.Development };
                var guard = new DevelopmentTopUpAccessGuard(context, environment, accessor);

                Environment.SetEnvironmentVariable("DevelopmentTestTopUp__Enabled", "false");
                Assert.False(guard.IsAllowed());

                Environment.SetEnvironmentVariable("DevelopmentTestTopUp__Enabled", "true");
                Assert.True(guard.IsAllowed());

                environment.EnvironmentName = Environments.Production;
                Assert.False(guard.IsAllowed());

                environment.EnvironmentName = Environments.Development;
                httpContext.Connection.RemoteIpAddress = IPAddress.Parse("192.0.2.10");
                Assert.False(guard.IsAllowed());

                httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
                using var wrongServerContext = new EcoBicycleContext(new DbContextOptionsBuilder<EcoBicycleContext>()
                    .UseSqlServer("Server=localhost;Database=EcoBicycleDb;Trusted_Connection=True")
                    .Options);
                Assert.False(new DevelopmentTopUpAccessGuard(wrongServerContext, environment, accessor).IsAllowed());

                using var wrongCatalogContext = new EcoBicycleContext(new DbContextOptionsBuilder<EcoBicycleContext>()
                    .UseSqlServer(@"Server=(localdb)\MSSQLLocalDB;Database=OtherDb;Trusted_Connection=True")
                    .Options);
                Assert.False(new DevelopmentTopUpAccessGuard(wrongCatalogContext, environment, accessor).IsAllowed());

                using var sqliteContext = TestContextFactory.CreateContext();
                Assert.False(new DevelopmentTopUpAccessGuard(
                    sqliteContext, environment, accessor).IsAllowed());
            }
            finally
            {
                Environment.SetEnvironmentVariable("DevelopmentTestTopUp__Enabled", previousValue);
            }
        }

        private sealed class TestHostEnvironment : IHostEnvironment
        {
            public string EnvironmentName { get; set; } = Environments.Development;
            public string ApplicationName { get; set; } = "EcoBicycle.Tests";
            public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        }
    }
}
