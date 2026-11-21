using System;
using System.Threading.Tasks;
using EcoBicycle.Data;
using EcoBicycle.Models;

namespace EcoBicycle.Services
{
    public sealed class DevelopmentTopUpService : IDevelopmentTopUpService
    {
        private readonly EcoBicycleContext _context;
        private readonly IDevelopmentTopUpAccessGuard _accessGuard;

        public DevelopmentTopUpService(EcoBicycleContext context, IDevelopmentTopUpAccessGuard accessGuard)
        {
            _context = context;
            _accessGuard = accessGuard;
        }

        public Task<ViDienTu> SimulateTopUpAsync(string taiKhoanId, decimal amount)
        {
            if (!_accessGuard.IsAllowed())
                throw new InvalidOperationException("Development test credit is not enabled for this request.");

            return new TopUpService(_context).SimulateTopUpAsync(taiKhoanId, amount);
        }
    }
}
