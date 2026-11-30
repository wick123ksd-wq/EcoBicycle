using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Claims;
using EcoBicycle.Configuration;
using EcoBicycle.Controllers;
using EcoBicycle.Data;
using EcoBicycle.Models;
using EcoBicycle.Services;
using EcoBicycle.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Xunit;

namespace EcoBicycle.Tests.Controllers
{
    public class BankTransferControllerSecurityTests
    {
        [Fact]
        public void CustomerActionsRequireCustomerRoleAndAntiForgeryOnMutations()
        {
            Assert.Contains(typeof(BankTransferController).GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "CUSTOMER");
            AssertHasAntiForgery(typeof(BankTransferController), nameof(BankTransferController.Create));
            AssertHasAntiForgery(typeof(BankTransferController), nameof(BankTransferController.UploadEvidence));
        }

        [Fact]
        public void AdminActionsRequireAdminRoleAndAntiForgeryOnMutations()
        {
            Assert.Contains(typeof(AdminTopUpController).GetCustomAttributes<AuthorizeAttribute>(), a => a.Roles == "ADMIN");
            AssertHasAntiForgery(typeof(AdminTopUpController), nameof(AdminTopUpController.Approve));
            AssertHasAntiForgery(typeof(AdminTopUpController), nameof(AdminTopUpController.Reject));
        }

        [Fact]
        public async Task BankTransferIndex_ReturnsOnlyRequestsForAuthenticatedCustomer()
        {
            await using var context = TestContextFactory.CreateContext();
            var now = DateTime.UtcNow;
            context.TaiKhoans.AddRange(
                MakeAccount("customer-a", "customer-a@example.com"),
                MakeAccount("customer-b", "customer-b@example.com"));
            context.ViDienTus.AddRange(
                new ViDienTu { IdVi = "wallet-a", IdTaiKhoan = "customer-a", SoDuKhaDung = 40000m, NgayCapNhat = now },
                new ViDienTu { IdVi = "wallet-b", IdTaiKhoan = "customer-b", SoDuKhaDung = 90000m, NgayCapNhat = now });
            context.YeuCauNapTiens.AddRange(
                MakeRequest("request-a", "customer-a", "ECO-A", now),
                MakeRequest("request-b", "customer-b", "ECO-B", now));
            await context.SaveChangesAsync();

            var environment = new Mock<IWebHostEnvironment>();
            environment.SetupGet(x => x.ContentRootPath).Returns(Path.GetTempPath());
            environment.SetupGet(x => x.WebRootPath).Returns(Path.GetTempPath());
            var controller = new BankTransferController(
                context,
                Mock.Of<IBankTransferRequestService>(),
                Options.Create(new BankTransferOptions()),
                environment.Object,
                NullLogger<BankTransferController>.Instance)
            {
                ControllerContext = CreateControllerContext("customer-a", "CUSTOMER")
            };

            var result = Assert.IsType<ViewResult>(await controller.Index());
            var model = Assert.IsType<BankTransferIndexViewModel>(result.Model);

            Assert.Equal(40000m, model.WalletBalance);
            Assert.Equal("request-a", Assert.Single(model.Requests).RequestId);
            Assert.DoesNotContain(model.Requests, request => request.RequestId == "request-b");
        }

        [Fact]
        public async Task BankTransferIndex_ProjectsEvidencePresenceWithoutExposingStoredFilename()
        {
            await using var context = TestContextFactory.CreateContext();
            var now = DateTime.UtcNow;
            context.TaiKhoans.Add(MakeAccount("customer-a", "customer-a@example.com"));
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = "wallet-a", IdTaiKhoan = "customer-a", SoDuKhaDung = 40000m, NgayCapNhat = now
            });
            var noEvidence = MakeRequest("request-no-evidence", "customer-a", "ECO-NO-EVIDENCE", now);
            noEvidence.TrangThai = "REJECTED";
            noEvidence.LyDoTuChoi = "Reference not verified";
            var withEvidence = MakeRequest("request-with-evidence", "customer-a", "ECO-WITH-EVIDENCE", now.AddMinutes(1));
            withEvidence.TenTepBienLai = "private-evidence.png";
            context.YeuCauNapTiens.AddRange(noEvidence, withEvidence);
            await context.SaveChangesAsync();

            var environment = new Mock<IWebHostEnvironment>();
            environment.SetupGet(x => x.ContentRootPath).Returns(Path.GetTempPath());
            environment.SetupGet(x => x.WebRootPath).Returns(Path.GetTempPath());
            var controller = new BankTransferController(
                context,
                Mock.Of<IBankTransferRequestService>(),
                Options.Create(new BankTransferOptions()),
                environment.Object,
                NullLogger<BankTransferController>.Instance)
            {
                ControllerContext = CreateControllerContext("customer-a", "CUSTOMER")
            };

            var result = Assert.IsType<ViewResult>(await controller.Index());
            var model = Assert.IsType<BankTransferIndexViewModel>(result.Model);
            var rows = model.Requests.ToDictionary(request => request.RequestId);

            Assert.False(rows["request-no-evidence"].HasEvidence);
            Assert.Equal("REJECTED", rows["request-no-evidence"].Status);
            Assert.Equal("Reference not verified", rows["request-no-evidence"].RejectionReason);
            Assert.True(rows["request-with-evidence"].HasEvidence);
        }

        [Fact]
        public async Task CustomerCallsToAdminReviewAndEvidenceActionsAreForbiddenWithoutChanges()
        {
            await using var context = TestContextFactory.CreateContext();
            var now = DateTime.UtcNow;
            context.TaiKhoans.Add(MakeAccount("customer-a", "customer-a@example.com"));
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = "wallet-a", IdTaiKhoan = "customer-a", SoDuKhaDung = 40000m, NgayCapNhat = now
            });
            var request = MakeRequest("request-a", "customer-a", "ECO-A", now);
            request.TenTepBienLai = "not-public.png";
            context.YeuCauNapTiens.Add(request);
            await context.SaveChangesAsync();

            var evidenceStore = new TrackingEvidenceStore();
            var service = new BankTransferRequestService(context, new TopUpService(context), evidenceStore);
            var controller = new AdminTopUpController(
                context,
                service,
                NullLogger<AdminTopUpController>.Instance)
            {
                ControllerContext = CreateControllerContext("customer-a", "CUSTOMER")
            };

            var approveResult = await controller.Approve("request-a", new ApproveBankTransferViewModel
            {
                ConfirmedFundsReceived = true,
                BankTransactionReference = "CUSTOMER-SUBMITTED-REF",
                EvidenceSnapshot = "not-public.png"
            });
            var rejectResult = await controller.Reject("request-a", new RejectBankTransferViewModel
            {
                Reason = "Customer must not reject requests."
            });
            var evidenceResult = await controller.Evidence("request-a");

            Assert.IsType<ForbidResult>(approveResult);
            Assert.IsType<ForbidResult>(rejectResult);
            Assert.IsType<ForbidResult>(evidenceResult);
            Assert.Equal(0, evidenceStore.OpenReadCalls);

            context.ChangeTracker.Clear();
            var savedRequest = await context.YeuCauNapTiens.SingleAsync();
            Assert.Equal("PENDING", savedRequest.TrangThai);
            Assert.Null(savedRequest.IdAdminXuLy);
            Assert.Null(savedRequest.IdGiaoDichVi);
            Assert.Equal(40000m, (await context.ViDienTus.SingleAsync()).SoDuKhaDung);
            Assert.Empty(await context.KhoanNos.ToListAsync());
            Assert.Empty(await context.GiaoDichVis.ToListAsync());
        }

        [Fact]
        public void ReceiveQr_ServesJpegBytesAsImageJpeg()
        {
            var projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."));
            var webRoot = Path.Combine(projectRoot, "EcoBicycle", "wwwroot");
            var environment = new Mock<IWebHostEnvironment>();
            environment.SetupGet(x => x.WebRootPath).Returns(webRoot);
            environment.SetupGet(x => x.ContentRootPath).Returns(Path.Combine(projectRoot, "EcoBicycle"));
            var context = TestContextFactory.CreateContext();
            using (context)
            {
                var controller = new BankTransferController(
                    context,
                    Mock.Of<IBankTransferRequestService>(),
                    Options.Create(new BankTransferOptions { QrImagePath = "images/payment/bidv-receive-qr.jpg" }),
                    environment.Object,
                    NullLogger<BankTransferController>.Instance);

                var result = Assert.IsType<FileStreamResult>(controller.ReceiveQr());

                Assert.Equal("image/jpeg", result.ContentType);
                result.FileStream.Dispose();
            }
        }

        private static void AssertHasAntiForgery(System.Type controllerType, string actionName)
        {
            var method = controllerType.GetMethods().Single(m =>
                m.Name == actionName && m.GetCustomAttribute<HttpPostAttribute>() != null);
            Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }

        private static ControllerContext CreateControllerContext(string accountId, string role) => new()
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, accountId),
                    new Claim(ClaimTypes.Role, role)
                ], "test"))
            }
        };

        private static TaiKhoan MakeAccount(string id, string email) => new()
        {
            IdTaiKhoan = id,
            HoTen = id,
            Email = email,
            MatKhauMaHoa = "test-hash",
            SoDienThoai = "0123456789",
            VaiTro = "CUSTOMER",
            TrangThai = "ACTIVE",
            NgayTao = DateTime.UtcNow
        };

        private static YeuCauNapTien MakeRequest(string id, string customerId, string transferReference, DateTime createdAt) => new()
        {
            IdYeuCauNapTien = id,
            IdTaiKhoan = customerId,
            SoTien = 10000m,
            MaChuyenKhoan = transferReference,
            TrangThai = "PENDING",
            NgayTao = createdAt
        };

        private sealed class TrackingEvidenceStore : IBankTransferEvidenceStore
        {
            public int OpenReadCalls { get; private set; }

            public Task<string> SaveAsync(IFormFile file) => Task.FromResult(Guid.NewGuid().ToString("N") + ".png");

            public Task<Stream?> OpenReadAsync(string storedFileName)
            {
                OpenReadCalls++;
                return Task.FromResult<Stream?>(new MemoryStream([1, 2, 3]));
            }

            public Task DeleteAsync(string? storedFileName) => Task.CompletedTask;

            public string GetContentType(string storedFileName) => "image/png";
        }
    }
}
