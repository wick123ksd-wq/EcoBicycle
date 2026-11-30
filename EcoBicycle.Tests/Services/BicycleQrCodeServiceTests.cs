using EcoBicycle.Services;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public class BicycleQrCodeServiceTests
    {
        [Fact]
        public void GenerateSvg_ProducesAnActualSvgQrImage()
        {
            var svg = new BicycleQrCodeService().GenerateSvg("ECO-QR-UNIQUE-TEST-TOKEN");

            Assert.Contains("<svg", svg);
            Assert.Contains("<path", svg);
            Assert.Contains("viewBox", svg);
        }
    }
}
