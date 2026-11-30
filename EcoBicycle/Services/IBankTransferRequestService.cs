using System.IO;
using System.Threading.Tasks;
using EcoBicycle.Models;
using Microsoft.AspNetCore.Http;

namespace EcoBicycle.Services
{
    public sealed record TopUpEvidenceDownload(Stream Content, string ContentType, string FileName);

    public interface IBankTransferRequestService
    {
        Task<YeuCauNapTien> CreateAsync(string customerId, decimal amount, string? customerBankReference, IFormFile? paymentSlip);
        Task<YeuCauNapTien> UploadEvidenceAsync(string customerId, string requestId, string? customerBankReference, IFormFile paymentSlip);
        Task ApproveAsync(string requestId, string adminId, bool confirmedFundsReceived, string verifiedBankReference, string? expectedEvidenceFileName = null);
        Task RejectAsync(string requestId, string adminId, string reason);
        Task<TopUpEvidenceDownload?> OpenEvidenceForAdminAsync(string requestId, string adminId);
    }
}
