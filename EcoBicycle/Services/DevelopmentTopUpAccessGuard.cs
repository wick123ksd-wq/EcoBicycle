using System;
using System.Net;
using EcoBicycle.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EcoBicycle.Services
{
    public sealed class DevelopmentTopUpAccessGuard : IDevelopmentTopUpAccessGuard
    {
        private const string OptInEnvironmentVariable = "DevelopmentTestTopUp__Enabled";
        private const string AllowedDataSource = @"(localdb)\MSSQLLocalDB";
        private const string AllowedDatabase = "EcoBicycleDb";

        private readonly EcoBicycleContext _context;
        private readonly IHostEnvironment _environment;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public DevelopmentTopUpAccessGuard(
            EcoBicycleContext context,
            IHostEnvironment environment,
            IHttpContextAccessor httpContextAccessor)
        {
            _context = context;
            _environment = environment;
            _httpContextAccessor = httpContextAccessor;
        }

        public bool IsAllowed()
        {
            var remoteAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress;
            if (!_environment.IsDevelopment() ||
                !string.Equals(Environment.GetEnvironmentVariable(OptInEnvironmentVariable), "true", StringComparison.OrdinalIgnoreCase) ||
                remoteAddress == null || !IPAddress.IsLoopback(remoteAddress) ||
                !string.Equals(_context.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal))
            {
                return false;
            }

            var connection = _context.Database.GetDbConnection();
            return string.Equals(connection.DataSource, AllowedDataSource, StringComparison.Ordinal) &&
                   string.Equals(connection.Database, AllowedDatabase, StringComparison.Ordinal);
        }
    }
}
