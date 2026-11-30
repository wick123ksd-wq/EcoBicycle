using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using EcoBicycle.Data;
using EcoBicycle.Models;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EcoBicycle.Tests.Integration;

public sealed class BankTransferHttpSecurityTests : IAsyncLifetime
{
    private BankTransferWebApplicationFactory _factory = null!;
    private HttpClient _customerA = null!;
    private HttpClient _customerB = null!;
    private HttpClient _admin = null!;

    public async Task InitializeAsync()
    {
        _factory = new BankTransferWebApplicationFactory();
        var clientOptions = new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost")
        };
        _customerA = _factory.CreateClient(clientOptions);
        _customerA.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-a");
        _customerB = _factory.CreateClient(clientOptions);
        _customerB.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "customer-b");
        _admin = _factory.CreateClient(clientOptions);
        _admin.DefaultRequestHeaders.Add(BankTransferWebApplicationFactory.TestIdentityHeader, "admin");

        await _factory.AssertSqliteProviderAsync();
        await _factory.InitializeDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        _customerA.Dispose();
        _customerB.Dispose();
        _admin.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task CustomerA_SeesOnlyOwnBankTransferAndWalletHistory()
    {
        var transferResponse = await _customerA.GetAsync("/BankTransfer");
        var transferHtml = await transferResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, transferResponse.StatusCode);
        Assert.Contains("ECO-HTTP-CUSTOMER-A", transferHtml);
        Assert.DoesNotContain("ECO-HTTP-CUSTOMER-B", transferHtml);
        Assert.DoesNotContain(BankTransferWebApplicationFactory.CustomerBRequestId, transferHtml);
        Assert.Contains("name=\"Form.Amount\"", transferHtml);
        Assert.Contains("data-topup-amount=\"10000\"", transferHtml);
        Assert.Contains("data-topup-amount=\"20000\"", transferHtml);
        Assert.Contains("data-topup-amount=\"50000\"", transferHtml);
        Assert.Contains("data-topup-amount=\"100000\"", transferHtml);

        var walletResponse = await _customerA.GetAsync("/Wallet");
        var walletHtml = await walletResponse.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, walletResponse.StatusCode);
        Assert.Contains("ECO-HTTP-CUSTOMER-A", walletHtml);
        Assert.DoesNotContain("ECO-HTTP-CUSTOMER-B", walletHtml);
        Assert.DoesNotContain(BankTransferWebApplicationFactory.CustomerBRequestId, walletHtml);
    }

    [Fact]
    public async Task CustomerCannotUploadEvidenceForAnotherCustomerRequest_AndFinancialStateIsUnchanged()
    {
        var before = await ReadFinancialSnapshotAsync();
        var token = await GetAntiforgeryTokenAsync(_customerA, "/BankTransfer");
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(token), "__RequestVerificationToken");
        form.Add(new StringContent("CUSTOMER-A-REFERENCE"), "BankTransactionReference");
        var evidence = new ByteArrayContent([1, 2, 3]);
        evidence.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(evidence, "PaymentSlip", "receipt.bin");

        var response = await _customerA.PostAsync(
            $"/BankTransfer/UploadEvidence/{BankTransferWebApplicationFactory.CustomerBRequestId}", form);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertFinancialSnapshotUnchangedAsync(before);
    }

    [Fact]
    public async Task CustomerCannotAccessAdminListApproveRejectOrEvidence_AndFinancialStateIsUnchanged()
    {
        var before = await ReadFinancialSnapshotAsync();
        var token = await GetAntiforgeryTokenAsync(_customerA, "/BankTransfer");

        Assert.Equal(HttpStatusCode.Forbidden, (await _customerA.GetAsync("/AdminTopUp")).StatusCode);

        using var approveForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["BankTransactionReference"] = "CUSTOMER-CANNOT-APPROVE",
            ["ConfirmedFundsReceived"] = "true",
            ["EvidenceSnapshot"] = BankTransferWebApplicationFactory.CustomerAEvidenceName
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _customerA.PostAsync(
            $"/AdminTopUp/Approve/{BankTransferWebApplicationFactory.CustomerARequestId}", approveForm)).StatusCode);

        using var rejectForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Reason"] = "Customer cannot reject requests."
        });
        Assert.Equal(HttpStatusCode.Forbidden, (await _customerA.PostAsync(
            $"/AdminTopUp/Reject/{BankTransferWebApplicationFactory.CustomerARequestId}", rejectForm)).StatusCode);

        var evidenceResponse = await _customerA.GetAsync(
            $"/AdminTopUp/Evidence/{BankTransferWebApplicationFactory.CustomerARequestId}");
        Assert.Equal(HttpStatusCode.Forbidden, evidenceResponse.StatusCode);
        AssertEvidenceNotExposed(await evidenceResponse.Content.ReadAsByteArrayAsync());

        await AssertFinancialSnapshotUnchangedAsync(before);
    }

    [Fact]
    public async Task CustomerB_CannotRetrieveCustomerAPrivateEvidence_AndFinancialStateIsUnchanged()
    {
        var before = await ReadFinancialSnapshotAsync();
        var response = await _customerB.GetAsync(
            $"/AdminTopUp/Evidence/{BankTransferWebApplicationFactory.CustomerARequestId}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        AssertEvidenceNotExposed(await response.Content.ReadAsByteArrayAsync());
        await AssertFinancialSnapshotUnchangedAsync(before);
    }

    [Fact]
    public async Task CustomerCannotAccessAdminEndpointsEvenWithValidAntiforgeryTokens()
    {
        var before = await ReadFinancialSnapshotAsync();
        var token = await GetAntiforgeryTokenAsync(_customerB, "/BankTransfer");
        using var approveForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["BankTransactionReference"] = "CUSTOMER-B-APPROVAL-ATTEMPT",
            ["ConfirmedFundsReceived"] = "true",
            ["EvidenceSnapshot"] = BankTransferWebApplicationFactory.CustomerBEvidenceName
        });
        using var rejectForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Reason"] = "Customer B cannot reject."
        });

        var approve = await _customerB.PostAsync($"/AdminTopUp/Approve/{BankTransferWebApplicationFactory.CustomerBRequestId}", approveForm);
        var reject = await _customerB.PostAsync($"/AdminTopUp/Reject/{BankTransferWebApplicationFactory.CustomerBRequestId}", rejectForm);

        Assert.Equal(HttpStatusCode.Forbidden, approve.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reject.StatusCode);
        await AssertFinancialSnapshotUnchangedAsync(before);
    }

    [Fact]
    public async Task MissingAndInvalidAntiforgeryTokensAreRejected()
    {
        var before = await ReadFinancialSnapshotAsync();
        await GetAntiforgeryTokenAsync(_customerA, "/BankTransfer"); // Establish the antiforgery cookie.
        using var missingTokenForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Form.Amount"] = "15000"
        });
        var missing = await _customerA.PostAsync("/BankTransfer/Create", missingTokenForm);

        using var invalidTokenForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = "not-a-valid-antiforgery-token",
            ["Form.Amount"] = "15000"
        });
        var invalid = await _customerA.PostAsync("/BankTransfer/Create", invalidTokenForm);

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        await AssertFinancialSnapshotUnchangedAsync(before);
    }

    [Fact]
    public async Task ValidAntiforgeryTokenAllowsAuthorizedCustomerRequestWithoutWalletCredit()
    {
        var before = await ReadFinancialSnapshotAsync();
        var token = await GetAntiforgeryTokenAsync(_customerA, "/BankTransfer");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Form.Amount"] = "15000"
        });

        var response = await _customerA.PostAsync("/BankTransfer/Create", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var after = await ReadFinancialSnapshotAsync();
        Assert.Equal(3, after.Requests.Count);
        Assert.Equal("PENDING", after.Requests.Single(x => x.AccountId == BankTransferWebApplicationFactory.CustomerAId && x.Id != BankTransferWebApplicationFactory.CustomerARequestId).Status);
        Assert.Equal(before.Ledger, after.Ledger);
        Assert.Equal(40000m, after.Wallets.Single(x => x.AccountId == BankTransferWebApplicationFactory.CustomerAId).Balance);
    }

    [Fact]
    public async Task AdminCanAccessPendingRequestAndPrivateEvidenceEndpoints()
    {
        var pending = await _admin.GetAsync("/AdminTopUp");
        Assert.Equal(HttpStatusCode.OK, pending.StatusCode);
        var pendingHtml = await pending.Content.ReadAsStringAsync();
        Assert.Contains(BankTransferWebApplicationFactory.CustomerARequestId, pendingHtml);
        Assert.Contains(BankTransferWebApplicationFactory.CustomerBRequestId, pendingHtml);

        var approval = await _admin.GetAsync($"/AdminTopUp/Approve/{BankTransferWebApplicationFactory.CustomerARequestId}");
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);

        var evidence = await _admin.GetAsync($"/AdminTopUp/Evidence/{BankTransferWebApplicationFactory.CustomerARequestId}");
        Assert.Equal(HttpStatusCode.OK, evidence.StatusCode);
        Assert.Equal(IntegrationEvidenceStore.EvidenceBytes, await evidence.Content.ReadAsByteArrayAsync());
        Assert.Equal("no-store", evidence.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task AdminCannotSubmitSuccessStatusAsBankReference_AndFinancialStateRemainsUnchanged()
    {
        var before = await ReadFinancialSnapshotAsync();
        var response = await PostApprovalAsync(BankTransferWebApplicationFactory.CustomerARequestId, "Thành công");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var inputPosition = html.IndexOf("Mã giao dịch BIDV", StringComparison.Ordinal);
        var excerpt = inputPosition >= 0 ? html.Substring(inputPosition, Math.Min(900, html.Length - inputPosition)) : html[..Math.Min(1400, html.Length)];
        Assert.True(html.Contains("Hãy nhập mã giao dịch thực tế đã đối chiếu trong BIDV", StringComparison.Ordinal),
            $"Rendered approval excerpt: {excerpt}");
        await AssertFinancialSnapshotUnchangedAsync(before);
    }

    [Fact]
    public async Task ReusingAnotherRequestBankReferenceShowsClearErrorWithoutSecondCredit()
    {
        const string verifiedReference = "BIDV-HTTP-REFERENCE-ONCE";
        var firstApproval = await PostApprovalAsync(BankTransferWebApplicationFactory.CustomerARequestId, verifiedReference);
        Assert.Equal(HttpStatusCode.Redirect, firstApproval.StatusCode);
        var afterFirstApproval = await ReadFinancialSnapshotAsync();

        var duplicateApproval = await PostApprovalAsync(BankTransferWebApplicationFactory.CustomerBRequestId, verifiedReference);
        Assert.Equal(HttpStatusCode.OK, duplicateApproval.StatusCode);
        var duplicateHtml = WebUtility.HtmlDecode(await duplicateApproval.Content.ReadAsStringAsync());
        var duplicateInputPosition = duplicateHtml.IndexOf("Mã giao dịch BIDV", StringComparison.Ordinal);
        var duplicateExcerpt = duplicateInputPosition >= 0 ? duplicateHtml.Substring(duplicateInputPosition, Math.Min(900, duplicateHtml.Length - duplicateInputPosition)) : duplicateHtml[..Math.Min(1400, duplicateHtml.Length)];
        Assert.True(duplicateHtml.Contains("Mã giao dịch BIDV này đã được ghi nhận", StringComparison.Ordinal),
            $"Rendered approval excerpt: {duplicateExcerpt}");

        await AssertFinancialSnapshotUnchangedAsync(afterFirstApproval);
        var requestB = afterFirstApproval.Requests.Single(x => x.Id == BankTransferWebApplicationFactory.CustomerBRequestId);
        Assert.Equal("PENDING", requestB.Status);
    }

    [Fact]
    public async Task AdminWithValidAntiforgeryTokenCanRejectRequestWithoutCreditingWallet()
    {
        var before = await ReadFinancialSnapshotAsync();
        var token = await GetAntiforgeryTokenAsync(_admin, "/AdminTopUp");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Reason"] = "Test-only rejection after review."
        });

        var response = await _admin.PostAsync(
            $"/AdminTopUp/Reject/{BankTransferWebApplicationFactory.CustomerARequestId}", form);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
        var request = await context.YeuCauNapTiens.AsNoTracking()
            .SingleAsync(x => x.IdYeuCauNapTien == BankTransferWebApplicationFactory.CustomerARequestId);
        Assert.Equal("REJECTED", request.TrangThai);
        Assert.Equal(BankTransferWebApplicationFactory.AdminId, request.IdAdminXuLy);

        var after = await ReadFinancialSnapshotAsync();
        Assert.Equal(before.Wallets, after.Wallets);
        Assert.Equal(before.Debts, after.Debts);
        Assert.Equal(before.Ledger, after.Ledger);
    }

    [Fact]
    public async Task AdminApprovalCreditsPendingRequestAndReplayCannotCreditTwice()
    {
        var requestId = Guid.NewGuid().ToString();
        var customerId = Guid.NewGuid().ToString();
        const decimal initialBalance = 25000m;
        const decimal requestedAmount = 20000m;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            context.TaiKhoans.Add(new TaiKhoan
            {
                IdTaiKhoan = customerId,
                HoTen = "Approval Test Customer",
                Email = $"approval-{customerId}@example.test",
                MatKhauMaHoa = "integration-test-hash",
                SoDienThoai = "0123456789",
                VaiTro = "CUSTOMER",
                TrangThai = "ACTIVE",
                NgayTao = DateTime.UtcNow
            });
            context.ViDienTus.Add(new ViDienTu
            {
                IdVi = Guid.NewGuid().ToString(),
                IdTaiKhoan = customerId,
                SoDuKhaDung = initialBalance,
                NgayCapNhat = DateTime.UtcNow
            });
            context.YeuCauNapTiens.Add(new YeuCauNapTien
            {
                IdYeuCauNapTien = requestId,
                IdTaiKhoan = customerId,
                SoTien = requestedAmount,
                MaChuyenKhoan = $"HT{Guid.NewGuid():N}",
                MaGiaoDichKhachHang = null,
                TrangThai = "PENDING",
                NgayTao = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            var request = await context.YeuCauNapTiens.AsNoTracking().SingleAsync(x => x.IdYeuCauNapTien == requestId);
            Assert.Equal("PENDING", request.TrangThai);
            Assert.Null(request.MaGiaoDichKhachHang);
        }

        var approvalPage = await _admin.GetAsync($"/AdminTopUp/Approve/{requestId}");
        Assert.Equal(HttpStatusCode.OK, approvalPage.StatusCode);
        var html = await approvalPage.Content.ReadAsStringAsync();
        var token = GetInputValue(html, "__RequestVerificationToken");
        Assert.Equal(string.Empty, GetInputValue(html, "EvidenceSnapshot"));
        var verifiedReference = $"BIDV-HTTP-APPROVAL-{Guid.NewGuid():N}";

        using var approvalForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["BankTransactionReference"] = verifiedReference,
            ["ConfirmedFundsReceived"] = "true",
            ["EvidenceSnapshot"] = string.Empty
        });
        var response = await _admin.PostAsync($"/AdminTopUp/Approve/{requestId}", approvalForm);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
            var request = await context.YeuCauNapTiens.AsNoTracking().SingleAsync(x => x.IdYeuCauNapTien == requestId);
            Assert.Equal("APPROVED", request.TrangThai);
            Assert.Equal(BankTransferWebApplicationFactory.AdminId, request.IdAdminXuLy);
            Assert.Equal(verifiedReference, request.MaGiaoDichXacNhan);
            Assert.NotNull(request.IdGiaoDichVi);

            Assert.Equal(initialBalance + requestedAmount,
                await context.ViDienTus.AsNoTracking().Where(x => x.IdTaiKhoan == customerId)
                    .Select(x => x.SoDuKhaDung).SingleAsync());

            var credit = await context.GiaoDichVis.AsNoTracking()
                .SingleAsync(x => x.IdGiaoDich == request.IdGiaoDichVi);
            Assert.Equal("TOPUP", credit.LoaiGiaoDich);
            Assert.Equal("COMPLETED", credit.TrangThai);
            Assert.Equal(requestedAmount, credit.SoTien);
            Assert.Equal(1, await context.GiaoDichVis.AsNoTracking()
                .CountAsync(x => x.IdVi == credit.IdVi && x.LoaiGiaoDich == "TOPUP" && x.SoTien == requestedAmount));
        }

        using var replayForm = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["BankTransactionReference"] = verifiedReference,
            ["ConfirmedFundsReceived"] = "true",
            ["EvidenceSnapshot"] = string.Empty
        });
        var replay = await _admin.PostAsync($"/AdminTopUp/Approve/{requestId}", replayForm);
        Assert.Equal(HttpStatusCode.Redirect, replay.StatusCode);

        await using var verifyScope = _factory.Services.CreateAsyncScope();
        var verifyContext = verifyScope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
        Assert.Equal(initialBalance + requestedAmount,
            await verifyContext.ViDienTus.AsNoTracking().Where(x => x.IdTaiKhoan == customerId)
                .Select(x => x.SoDuKhaDung).SingleAsync());
        Assert.Single(await verifyContext.GiaoDichVis.AsNoTracking()
            .Where(x => x.LoaiGiaoDich == "TOPUP" && x.SoTien == requestedAmount).ToListAsync());
    }

    private async Task<string> GetAntiforgeryTokenAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var input = Regex.Match(html, "<input\\b[^>]*name=\"__RequestVerificationToken\"[^>]*>", RegexOptions.IgnoreCase);
        Assert.True(input.Success, "The requested page did not render an antiforgery token input.");
        var value = Regex.Match(input.Value, "\\bvalue=\"([^\"]+)\"", RegexOptions.IgnoreCase);
        Assert.True(value.Success, "The antiforgery token input did not contain a value.");
        return WebUtility.HtmlDecode(value.Groups[1].Value);
    }

    private async Task<HttpResponseMessage> PostApprovalAsync(string requestId, string verifiedReference)
    {
        var page = await _admin.GetAsync($"/AdminTopUp/Approve/{requestId}");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        var html = await page.Content.ReadAsStringAsync();
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = GetInputValue(html, "__RequestVerificationToken"),
            ["BankTransactionReference"] = verifiedReference,
            ["ConfirmedFundsReceived"] = "true",
            ["EvidenceSnapshot"] = GetInputValue(html, "EvidenceSnapshot")
        });
        return await _admin.PostAsync($"/AdminTopUp/Approve/{requestId}", form);
    }

    private static string GetInputValue(string html, string name)
    {
        var input = Regex.Match(html, $"<input\\b[^>]*name=\\\"{Regex.Escape(name)}\\\"[^>]*>", RegexOptions.IgnoreCase);
        Assert.True(input.Success, $"The approval page did not render the '{name}' input.");
        var value = Regex.Match(input.Value, "\\bvalue=\\\"([^\\\"]*)\\\"", RegexOptions.IgnoreCase);
        return value.Success ? WebUtility.HtmlDecode(value.Groups[1].Value) : string.Empty;
    }

    private async Task<FinancialSnapshot> ReadFinancialSnapshotAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<EcoBicycleContext>();
        await _factory.AssertSqliteProviderAsync();
        return new FinancialSnapshot(
            await context.ViDienTus.AsNoTracking().OrderBy(x => x.IdTaiKhoan)
                .Select(x => new WalletState(x.IdTaiKhoan, x.SoDuKhaDung)).ToListAsync(),
            await context.KhoanNos.AsNoTracking().OrderBy(x => x.IdKhoanNo)
                .Select(x => new DebtState(x.IdKhoanNo, x.IdTaiKhoan, x.SoTienConLai, x.TrangThai)).ToListAsync(),
            await context.YeuCauNapTiens.AsNoTracking().OrderBy(x => x.IdYeuCauNapTien)
                .Select(x => new RequestState(x.IdYeuCauNapTien, x.IdTaiKhoan, x.TrangThai, x.TenTepBienLai)).ToListAsync(),
            await context.GiaoDichVis.AsNoTracking().OrderBy(x => x.IdGiaoDich)
                .Select(x => new LedgerState(x.IdGiaoDich, x.IdVi, x.SoTien, x.LoaiGiaoDich, x.TrangThai)).ToListAsync());
    }

    private async Task AssertFinancialSnapshotUnchangedAsync(FinancialSnapshot before)
    {
        var after = await ReadFinancialSnapshotAsync();
        Assert.Equal(before.Wallets, after.Wallets);
        Assert.Equal(before.Debts, after.Debts);
        Assert.Equal(before.Requests, after.Requests);
        Assert.Equal(before.Ledger, after.Ledger);
    }

    private static void AssertEvidenceNotExposed(byte[] responseBody) =>
        Assert.True(responseBody.AsSpan().IndexOf(IntegrationEvidenceStore.EvidenceBytes) < 0,
            "The response body exposed the private evidence bytes.");

    private sealed record WalletState(string AccountId, decimal Balance);
    private sealed record DebtState(string Id, string AccountId, decimal Remaining, string Status);
    private sealed record RequestState(string Id, string AccountId, string Status, string? EvidenceName);
    private sealed record LedgerState(string Id, string WalletId, decimal Amount, string Type, string Status);
    private sealed record FinancialSnapshot(
        IReadOnlyList<WalletState> Wallets,
        IReadOnlyList<DebtState> Debts,
        IReadOnlyList<RequestState> Requests,
        IReadOnlyList<LedgerState> Ledger);
}
