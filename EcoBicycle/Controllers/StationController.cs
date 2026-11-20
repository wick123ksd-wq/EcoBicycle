using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;

namespace EcoBicycle.Controllers
{
    [Authorize(Roles = "CUSTOMER")]
    public class StationController : Controller
    {
        private readonly IStationService _stationService;

        public StationController(IStationService stationService)
        {
            _stationService = stationService;
        }

        // GET: /Station?query=...
        public async Task<IActionResult> Index(string? query)
        {
            var stations = await _stationService.GetActiveStationsAsync(query);
            ViewData["Query"] = query;
            return View(stations);
        }

        // GET: /Station/Details/{id}
        public async Task<IActionResult> Details(string id)
        {
            var details = await _stationService.GetStationDetailsAsync(id);
            if (details == null)
            {
                return NotFound();
            }
            return View(details);
        }
    }
}
