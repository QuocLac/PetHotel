using System.Net;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using PetHotel.Infrastructure.Integrations.VnPay;

namespace PetHotel.Tests.Unit.Payments;

public sealed class VnPaySandboxGatewayTests
{
    private const string SigningSecret = "vnpay-unit-test-key";
    private const string Merchant = "MYPET001";
    private const string SandboxUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";

    [Fact]
    public void SignedIpnRequiresTheMerchantAndTheExactPayload()
    {
        using var client = new HttpClient();
        var gateway = Gateway(client);
        var id = Guid.NewGuid();
        Dictionary<string, string> signed = new()
        {
            ["vnp_TxnRef"] = id.ToString("N"), ["vnp_TmnCode"] = Merchant, ["vnp_Amount"] = "15000000",
            ["vnp_PayDate"] = "20261125101500", ["vnp_ResponseCode"] = "00", ["vnp_TransactionStatus"] = "00",
            ["vnp_OrderInfo"] = "MyPet Sandbox", ["vnp_TransactionNo"] = "74285220"
        };
        var serialized = "vnp_Amount=15000000&vnp_OrderInfo=MyPet+Sandbox&vnp_PayDate=20261125101500" +
            $"&vnp_ResponseCode=00&vnp_TmnCode={Merchant}&vnp_TransactionNo=74285220&vnp_TransactionStatus=00&vnp_TxnRef={id:N}";
        signed["vnp_SecureHash"] = Sign(serialized);

        var receipt = Assert.IsType<PetHotel.Infrastructure.Application.Payments.GatewayReceipt>(gateway.ReadCallback(signed));
        Assert.True(receipt.Succeeded);
        Assert.Equal(id, receipt.RequestId);
        Assert.Equal(15000000, receipt.AmountInMinorUnits);
        Assert.Equal(new DateTime(2026, 11, 25, 3, 15, 0, DateTimeKind.Utc), receipt.PaidAtUtc);

        signed["vnp_Amount"] = "100";
        Assert.Null(gateway.ReadCallback(signed));
        signed["vnp_Amount"] = "15000000";
        signed["vnp_TmnCode"] = "OTHER001";
        signed["vnp_SecureHash"] = Sign(serialized.Replace(Merchant, "OTHER001"));
        Assert.Null(gateway.ReadCallback(signed));
    }

    [Fact]
    public void PaymentUrlUsesVndMinorUnitsAndNeverAllowsLiveGateway()
    {
        using var client = new HttpClient();
        var id = Guid.NewGuid();
        var now = new DateTime(2026, 11, 25, 3, 0, 0, DateTimeKind.Utc);
        var gateway = Gateway(client);
        var result = gateway.PaymentUrl(id, 150000, now, now.AddMinutes(15), "127.0.0.1");
        Assert.Equal("sandbox.vnpayment.vn", result.Host);
        Assert.Contains("vnp_Amount=15000000", result.Query);
        Assert.Contains("vnp_CreateDate=20261125100000", result.Query);
        Assert.Contains("vnp_ExpireDate=20261125101500", result.Query);
        var pairs = result.Query[1..].Split("&vnp_SecureHash=");
        Assert.Equal(Sign(pairs[0]).ToLowerInvariant(), pairs[1]);
        Assert.False(Gateway(client, "https://pay.vnpay.vn/vpcpay.html").Enabled);
        Assert.Equal("sandbox.vnpaytest.vn", Gateway(client, "https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html").PaymentUrl(id, 150000, now, now.AddMinutes(15), "127.0.0.1").Host);
        Assert.False(Gateway(client, "https://sandbox.vnpaytest.vn.example.com/paymentv2/vpcpay.html").Enabled);
    }

    [Theory]
    [InlineData(SandboxUrl, "sandbox.vnpayment.vn")]
    [InlineData("https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html", "sandbox.vnpaytest.vn")]
    public async Task QueryUsesTheMerchantApiAndVerifiesTheSignedResult(string url, string host)
    {
        var id = Guid.NewGuid();
        var now = new DateTime(2026, 11, 25, 3, 0, 0, DateTimeKind.Utc);
        using var client = new HttpClient(new ReplyHandler(async request =>
        {
            Assert.Equal(host, request.RequestUri?.Host);
            Assert.Equal("/merchant_webapi/api/transaction", request.RequestUri?.AbsolutePath);
            using var requestBody = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal("querydr", requestBody.RootElement.GetProperty("vnp_Command").GetString());
            Assert.Equal(id.ToString("N"), requestBody.RootElement.GetProperty("vnp_TxnRef").GetString());
            var signed = $"response|querydr|00|success|{Merchant}|{id:N}|15000000|NCB|20261125101500|123|01|00|MyPet||";
            var response = JsonSerializer.Serialize(new
            {
                vnp_ResponseId = "response", vnp_Command = "querydr", vnp_ResponseCode = "00", vnp_Message = "success",
                vnp_TmnCode = Merchant, vnp_TxnRef = id.ToString("N"), vnp_Amount = 15000000,
                vnp_BankCode = "NCB", vnp_PayDate = "20261125101500", vnp_TransactionNo = "123",
                vnp_TransactionType = "01", vnp_TransactionStatus = "00", vnp_OrderInfo = "MyPet",
                vnp_SecureHash = Sign(signed)
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response) };
        }));

        var result = await Gateway(client, url).Query(id, now, null, default);
        Assert.NotNull(result);
        Assert.Equal("QUERYDR", result.Source);
        Assert.Equal(15000000, result.AmountInMinorUnits);
        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task SignedRefundStillNeedsProviderSettlement()
    {
        var id = Guid.NewGuid();
        var refundId = Guid.NewGuid();
        var now = new DateTime(2026, 11, 25, 3, 0, 0, DateTimeKind.Utc);
        using var client = new HttpClient(new ReplyHandler(async request =>
        {
            Assert.Equal("/merchant_webapi/api/transaction", request.RequestUri?.AbsolutePath);
            var json = await request.Content!.ReadAsStringAsync();
            using var document = JsonDocument.Parse(json);
            var fields = document.RootElement;
            Assert.Equal("5000000", fields.GetProperty("vnp_Amount").GetString());
            Assert.Equal("03", fields.GetProperty("vnp_TransactionType").GetString());
            Assert.Equal(refundId.ToString("N"), fields.GetProperty("vnp_RequestId").GetString());
            string Read(string key) => fields.GetProperty(key).GetString()!;
            var input = string.Join("|", refundId.ToString("N"), "2.1.0", "refund", Merchant, "03", id.ToString("N"),
                "5000000", "123", "20261125100000", "MyPet Sandbox", Read("vnp_CreateDate"), "127.0.0.1", Read("vnp_OrderInfo"));
            Assert.Equal(Sign(input).ToLowerInvariant(), Read("vnp_SecureHash"));

            var payload = $"response|refund|00|processing|{Merchant}|{id:N}|5000000|NCB|20261125110000|987|03|05|{Read("vnp_OrderInfo")}";
            var body = JsonSerializer.Serialize(new
            {
                vnp_ResponseId = "response", vnp_Command = "refund", vnp_ResponseCode = "00",
                vnp_Message = "processing", vnp_TmnCode = Merchant, vnp_TxnRef = id.ToString("N"),
                vnp_Amount = 5000000, vnp_BankCode = "NCB", vnp_PayDate = "20261125110000", vnp_TransactionNo = "987",
                vnp_TransactionType = "03", vnp_TransactionStatus = "05", vnp_OrderInfo = Read("vnp_OrderInfo"),
                vnp_SecureHash = Sign(payload)
            });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }));
        var receipt = await Gateway(client).Refund(refundId, id, now, "123", 50_000, false, default);
        Assert.NotNull(receipt);
        Assert.False(receipt.Succeeded);
        Assert.Equal("05", receipt.TransactionStatus);
    }

    private sealed class ReplyHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => reply(request);
    }

    private static string Sign(string input) => Convert.ToHexString(HMACSHA512.HashData(
        Encoding.UTF8.GetBytes(SigningSecret), Encoding.UTF8.GetBytes(input)));

    private static VnPaySandboxGateway Gateway(HttpClient client, string url = SandboxUrl) =>
        new(client, new() { TmnCode = Merchant, HashSecret = SigningSecret, Environment = "SANDBOX", PaymentUrl = url }, TimeProvider.System);
}
