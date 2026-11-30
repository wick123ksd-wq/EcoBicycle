using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace EcoBicycle.Services
{
    public interface IBankTransferEvidenceStore
    {
        Task<string> SaveAsync(IFormFile file);
        Task<Stream?> OpenReadAsync(string storedFileName);
        Task DeleteAsync(string? storedFileName);
        string GetContentType(string storedFileName);
    }
}
