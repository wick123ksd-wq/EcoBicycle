using System.Collections.Generic;
using System.Threading.Tasks;
using EcoBicycle.ViewModels;

namespace EcoBicycle.Services
{
    public interface IStationService
    {
        /// <summary>
        /// Retrieves a list of active stations. If <paramref name="query"/> is provided, filters by station name or address (case‑insensitive, partial match).
        /// Each station includes the count of bicycles whose <c>TrangThai</c> equals "AVAILABLE".
        /// </summary>
        Task<IList<StationItemDto>> GetActiveStationsAsync(string? query = null);

        /// <summary>
        /// Retrieves detailed information for a single station identified by <paramref name="stationId"/>.
        /// Returns <c>null</c> if the station does not exist or is not active.
        /// </summary>
        Task<StationDetailsViewModel?> GetStationDetailsAsync(string stationId);
    }
}
