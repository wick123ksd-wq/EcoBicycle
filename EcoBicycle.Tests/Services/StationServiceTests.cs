using System.Linq;
using System.Threading.Tasks;
using EcoBicycle.Models;
using EcoBicycle.Services;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public class StationServiceTests
    {
        [Fact]
        public async Task CustomerStationBrowsingShowsOnlyActiveStations()
        {
            using var context = TestContextFactory.CreateContext();
            context.TramXes.AddRange(
                new TramXe { IdTram = "active-station", TenTram = "Active", DiaChi = "One", SucChua = 3, TrangThai = "ACTIVE" },
                new TramXe { IdTram = "inactive-station", TenTram = "Inactive", DiaChi = "Two", SucChua = 3, TrangThai = "INACTIVE" });
            await context.SaveChangesAsync();
            var service = new StationService(context);

            var stations = await service.GetActiveStationsAsync();
            var inactiveDetails = await service.GetStationDetailsAsync("inactive-station");

            Assert.Equal("active-station", Assert.Single(stations).IdTram);
            Assert.Null(inactiveDetails);
        }
    }
}
