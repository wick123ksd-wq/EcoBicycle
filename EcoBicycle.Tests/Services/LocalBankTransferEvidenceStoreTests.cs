using System;
using System.IO;
using System.Threading.Tasks;
using EcoBicycle.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Services
{
    public sealed class LocalBankTransferEvidenceStoreTests
    {
        [Fact]
        public async Task OpenReadAsync_RejectsInvalidAndPathManipulatedStoredNames()
        {
            var root = CreateUniqueRoot();
            try
            {
                Directory.CreateDirectory(root);
                var sentinelPath = Path.Combine(root, "outside.png");
                await File.WriteAllTextAsync(sentinelPath, "private evidence");
                var store = CreateStore(root);
                foreach (var name in new[] { "../outside.png", "..\\outside.png", Path.GetFullPath(sentinelPath), "not-a-guid.png" })
                {
                    var result = await store.OpenReadAsync(name);
                    Assert.Null(result);
                }

                Assert.Equal("private evidence", await File.ReadAllTextAsync(sentinelPath));
            }
            finally
            {
                DeleteOwnedTestDirectory(root);
            }
        }

        [Fact]
        public async Task SaveAsync_UsesFileSignatureAndStoresEvidenceOutsideWebRoot()
        {
            var root = CreateUniqueRoot();
            var store = CreateStore(root);
            var pngSignature = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            using var content = new MemoryStream(pngSignature);
            var upload = new FormFile(content, 0, content.Length, "PaymentSlip", "misleading.pdf");

            try
            {
                var storedName = await store.SaveAsync(upload);

                Assert.Matches("^[0-9a-f]{32}\\.png$", storedName);
                var storedPath = Path.Combine(root, "App_Data", "TopUpEvidence", storedName);
                Assert.True(File.Exists(storedPath));
                Assert.False(File.Exists(Path.Combine(root, "wwwroot", storedName)));
                Assert.Equal("image/png", store.GetContentType(storedName));
                await using var saved = await store.OpenReadAsync(storedName);
                Assert.NotNull(saved);
                Assert.Equal(pngSignature, await ReadAllBytesAsync(saved!));
            }
            finally
            {
                DeleteOwnedTestDirectory(root);
            }
        }

        [Fact]
        public async Task SaveAsync_RejectsUnsupportedSignatureAndOversizedEvidence()
        {
            var root = CreateUniqueRoot();
            try
            {
                var store = CreateStore(root);
                using var invalidContent = new MemoryStream(new byte[] { 1, 2, 3, 4, 5 });
                var invalidUpload = new FormFile(invalidContent, 0, invalidContent.Length, "PaymentSlip", "receipt.png");
                await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(invalidUpload));

                var oversizedBytes = new byte[(int)LocalBankTransferEvidenceStore.MaximumFileLength + 1];
                using var oversizedContent = new MemoryStream(oversizedBytes);
                var oversizedUpload = new FormFile(oversizedContent, 0, oversizedContent.Length, "PaymentSlip", "large.png");
                await Assert.ThrowsAsync<ArgumentException>(() => store.SaveAsync(oversizedUpload));

                Assert.False(Directory.Exists(Path.Combine(root, "App_Data", "TopUpEvidence")));
            }
            finally
            {
                DeleteOwnedTestDirectory(root);
            }
        }

        private static string CreateUniqueRoot() =>
            Path.Combine(Path.GetTempPath(), "EcoBicycleEvidenceTests", Guid.NewGuid().ToString("N"));

        private static LocalBankTransferEvidenceStore CreateStore(string root)
        {
            var environment = new Mock<IWebHostEnvironment>();
            environment.SetupGet(x => x.ContentRootPath).Returns(root);
            return new LocalBankTransferEvidenceStore(environment.Object);
        }

        private static async Task<byte[]> ReadAllBytesAsync(Stream stream)
        {
            await using var output = new MemoryStream();
            await stream.CopyToAsync(output);
            return output.ToArray();
        }

        private static void DeleteOwnedTestDirectory(string root)
        {
            var testRoot = Path.Combine(Path.GetTempPath(), "EcoBicycleEvidenceTests");
            var fullRoot = Path.GetFullPath(root);
            var fullTestRoot = Path.GetFullPath(testRoot) + Path.DirectorySeparatorChar;
            if (!fullRoot.StartsWith(fullTestRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Refusing to remove a path outside the unique test directory.");
            if (Directory.Exists(fullRoot))
                Directory.Delete(fullRoot, recursive: true);
        }
    }
}
