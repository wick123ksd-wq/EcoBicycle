using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace EcoBicycle.Services
{
    public sealed class LocalBankTransferEvidenceStore : IBankTransferEvidenceStore
    {
        public const long MaximumFileLength = 5 * 1024 * 1024;
        private readonly string _evidenceDirectory;

        public LocalBankTransferEvidenceStore(IWebHostEnvironment environment)
        {
            _evidenceDirectory = Path.Combine(environment.ContentRootPath, "App_Data", "TopUpEvidence");
        }

        public async Task<string> SaveAsync(IFormFile file)
        {
            if (file == null || file.Length <= 0 || file.Length > MaximumFileLength)
                throw new ArgumentException("Upload a payment slip no larger than 5 MB.", nameof(file));

            await using var input = file.OpenReadStream();
            await using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(chunk.AsMemory(0, chunk.Length))) > 0)
            {
                if (buffer.Length + read > MaximumFileLength)
                    throw new ArgumentException("Upload a payment slip no larger than 5 MB.", nameof(file));
                await buffer.WriteAsync(chunk.AsMemory(0, read));
            }

            var bytes = buffer.ToArray();
            var extension = DetectSafeExtension(bytes);
            if (extension == null)
                throw new ArgumentException("Payment slip must be a valid PNG, JPEG, WebP or PDF file.", nameof(file));

            Directory.CreateDirectory(_evidenceDirectory);
            var storedName = Guid.NewGuid().ToString("N") + extension;
            var path = GetFullPath(storedName);
            await File.WriteAllBytesAsync(path, bytes);
            return storedName;
        }

        public Task<Stream?> OpenReadAsync(string storedFileName)
        {
            var path = TryGetFullPath(storedFileName);
            if (path == null || !File.Exists(path))
                return Task.FromResult<Stream?>(null);

            Stream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            return Task.FromResult<Stream?>(stream);
        }

        public Task DeleteAsync(string? storedFileName)
        {
            var path = storedFileName == null ? null : TryGetFullPath(storedFileName);
            if (path != null && File.Exists(path))
                File.Delete(path);
            return Task.CompletedTask;
        }

        public string GetContentType(string storedFileName) => Path.GetExtension(storedFileName).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" => "image/jpeg",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };

        private string GetFullPath(string storedFileName) => Path.Combine(_evidenceDirectory, storedFileName);

        private string? TryGetFullPath(string storedFileName)
        {
            var extension = Path.GetExtension(storedFileName).ToLowerInvariant();
            var baseName = Path.GetFileNameWithoutExtension(storedFileName);
            if (!Guid.TryParseExact(baseName, "N", out _) ||
                extension is not (".png" or ".jpg" or ".webp" or ".pdf") ||
                !string.Equals(Path.GetFileName(storedFileName), storedFileName, StringComparison.Ordinal))
                return null;

            return GetFullPath(storedFileName);
        }

        private static string? DetectSafeExtension(byte[] bytes)
        {
            if (bytes.Length >= 8 && bytes.Take(8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
                return ".png";
            if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff)
                return ".jpg";
            if (bytes.Length >= 12 &&
                System.Text.Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" &&
                System.Text.Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP")
                return ".webp";
            if (bytes.Length >= 5 && System.Text.Encoding.ASCII.GetString(bytes, 0, 5) == "%PDF-")
                return ".pdf";
            return null;
        }
    }
}
