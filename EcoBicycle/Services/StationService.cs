using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using EcoBicycle.Models;
using EcoBicycle.ViewModels;

namespace EcoBicycle.Services
{
    public class StationService : IStationService
    {
        private readonly EcoBicycle.Data.EcoBicycleContext _context;
        private const string ActiveStatus = "ACTIVE";
        private const string AvailableBikeStatus = "AVAILABLE";

        public StationService(EcoBicycle.Data.EcoBicycleContext context)
        {
            _context = context;
        }

        public async Task<IList<StationItemDto>> GetActiveStationsAsync(string? query = null)
        {
            var stationsQuery = _context.TramXes
                .Where(s => s.TrangThai == ActiveStatus);

            if (!string.IsNullOrWhiteSpace(query))
            {
                var q = query.Trim().ToLowerInvariant();
                stationsQuery = stationsQuery.Where(s =>
                    EF.Functions.Like(s.TenTram.ToLower(), $"%{q}%") ||
                    EF.Functions.Like(s.DiaChi.ToLower(), $"%{q}%"));
            }

            var result = await stationsQuery
                .Select(s => new StationItemDto
                {
                    IdTram = s.IdTram,
                    TenTram = s.TenTram,
                    DiaChi = s.DiaChi,
                    AvailableBikeCount = s.XeDaps.Count(b => b.TrangThai == AvailableBikeStatus)
                })
                .ToListAsync();

            return result;
        }

        public async Task<StationDetailsViewModel?> GetStationDetailsAsync(string stationId)
        {
            var station = await _context.TramXes
                .Where(s => s.IdTram == stationId && s.TrangThai == ActiveStatus)
                .Select(s => new StationDetailsViewModel
                {
                    IdTram = s.IdTram,
                    TenTram = s.TenTram,
                    DiaChi = s.DiaChi,
                    SucChua = s.SucChua,
                    TrangThai = s.TrangThai,
                    AvailableBikeCount = s.XeDaps.Count(b => b.TrangThai == AvailableBikeStatus),
                    Bicycles = s.XeDaps.Select(b => new BicycleDto
                    {
                        IdXe = b.IdXe,
                        TenXe = b.TenXe,
                        LoaiXe = b.LoaiXe,
                        TrangThai = b.TrangThai
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            // If station does not exist or is inactive, return null (controller will handle 404)
            return station;
        }
    }
}
