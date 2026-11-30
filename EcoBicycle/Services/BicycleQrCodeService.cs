using QRCoder;

namespace EcoBicycle.Services
{
    public sealed class BicycleQrCodeService : IBicycleQrCodeService
    {
        public string GenerateSvg(string value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);

            using var generator = new QRCodeGenerator();
            using var qrData = generator.CreateQrCode(value, QRCodeGenerator.ECCLevel.Q);
            var renderer = new SvgQRCode(qrData);
            return renderer.GetGraphic(8);
        }
    }
}
