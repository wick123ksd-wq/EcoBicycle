namespace EcoBicycle.Configuration
{
    public sealed class BankTransferOptions
    {
        public const string SectionName = "BankTransfer";

        public string BankName { get; set; } = string.Empty;
        public string BeneficiaryName { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        // Web-root-relative local path, for example images/bidv-transfer-qr.png.
        public string? QrImagePath { get; set; }
    }
}
