using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Domain;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Models.Payments;

namespace PetHotel.Tests.Integration.Payments;

public sealed class VnPayHttpTests
{
    [Fact]
    public async Task CustomerUsesOrderDetailsAndCannotStartWhenSandboxCheckoutIsDisabled()
    {
        await using var host = new AuthHost(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ISandboxGateway>(new GatewayStub()));
            services.Replace(ServiceDescriptor.Singleton(new SandboxPaymentPolicy(true, true)));
        });
        using var browser = host.Browser();
        await browser.Login();
        using var workspace = await browser.Send(HttpMethod.Get, "/Home/Customer");
        Assert.Equal(HttpStatusCode.OK, workspace.StatusCode);
        Assert.DoesNotContain("href=\"/Customer/OnlinePayments\"", await workspace.Content.ReadAsStringAsync());

        using var oldLink = await browser.Send(HttpMethod.Get, "/Customer/OnlinePayments");
        Assert.Equal(HttpStatusCode.Redirect, oldLink.StatusCode);
        Assert.Equal("/Customer/Bookings", oldLink.Headers.Location?.OriginalString);

        var booking = Guid.NewGuid();
        using var start = await browser.Send(HttpMethod.Post, "/Customer/OnlinePayments/Start", new()
        {
            ["__RequestVerificationToken"] = await browser.Csrf("/Home/Customer"),
            ["target"] = booking.ToString("D"),
            ["purpose"] = "DEPOSIT"
        });
        Assert.Equal(HttpStatusCode.Redirect, start.StatusCode);
        Assert.Equal($"/Customer/Bookings/{booking:D}#booking-payment", start.Headers.Location?.OriginalString);
    }

    [Theory]
    [InlineData("SUCCEEDED", "Giao dịch đã được xác nhận")]
    [InlineData("DISCREPANCY", "Giao dịch cần kiểm tra")]
    [InlineData("REJECTED", "Yêu cầu hoàn bị từ chối")]
    public void PaymentStatusUsesProviderNeutralLanguage(string status, string expected)
    {
        Assert.Equal(expected, OnlinePaymentDisplay.Status(status));
    }

    [Fact]
    public void ReturningCustomerLandsOnTheTransactionInTheCorrectService()
    {
        var booking = Guid.NewGuid();
        var appointment = Guid.NewGuid();
        var receipt = new VnPaySandboxPayment { Id = Guid.NewGuid(), BookingId = booking, ExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1) };
        Assert.Equal($"/Customer/Bookings/{booking:D}#payment-{receipt.Id:N}", OnlinePaymentDisplay.CustomerOrderPath(receipt, true));
        Assert.Equal("EXPIRED", OnlinePaymentDisplay.ForOrder(receipt, DateTime.UtcNow, false).Status);
        receipt.BookingId = null;
        receipt.GroomingAppointmentId = appointment;
        Assert.Equal($"/Customer/Grooming/{appointment:D}#payment-{receipt.Id:N}", OnlinePaymentDisplay.CustomerOrderPath(receipt, true));
        Assert.Equal($"/Customer/Grooming/{appointment:D}#grooming-payment", OnlinePaymentDisplay.CustomerOrderPath(receipt, false));
    }

    [Fact]
    public async Task ReturnRedirectsWithoutLedgerWriteAndInvalidIpnUsesProviderProtocol()
    {
        var gateway = new GatewayStub();
        await using var host = new AuthHost(s =>
        {
            s.AddDataProtection().UseEphemeralDataProtectionProvider();
            s.Replace(ServiceDescriptor.Singleton<ISandboxGateway>(gateway));
            s.Replace(ServiceDescriptor.Singleton(new SandboxPaymentPolicy(false, false)));
        });
        using var browser = host.Browser();

        using var returnResponse = await browser.Send(HttpMethod.Get, "/Payments/VnPay/Return?callback=fixture");
        Assert.Equal(HttpStatusCode.Redirect, returnResponse.StatusCode);
        Assert.EndsWith($"/Customer/OnlinePayments/{gateway.Reference:D}", returnResponse.Headers.Location?.OriginalString);

        using var duplicate = await browser.Send(HttpMethod.Get, "/Payments/VnPay/Ipn?callback=fixture&callback=fixture");
        Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        using var body = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync());
        Assert.Equal("97", body.RootElement.GetProperty("RspCode").GetString());

        using var replay = await browser.Send(HttpMethod.Get, $"/Customer/OnlinePayments/{gateway.Reference:D}");
        Assert.Equal(HttpStatusCode.Redirect, replay.StatusCode);
        Assert.Contains("/Account/Login", replay.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task LoopbackDisablesProviderIpnAndCanStillReceiveBrowserReturn()
    {
        var gateway = new GatewayStub();
        await using var host = new AuthHost(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<ISandboxGateway>(gateway));
            s.Replace(ServiceDescriptor.Singleton(new SandboxPaymentPolicy(true, true)));
        });
        using var browser = host.Browser();
        using var ipn = await browser.Send(HttpMethod.Get, "/Payments/VnPay/Ipn?callback=fixture");
        Assert.Equal(HttpStatusCode.NotFound, ipn.StatusCode);

        using var result = await browser.Send(HttpMethod.Get, "/Payments/VnPay/Return?callback=fixture");
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        Assert.EndsWith($"/Customer/OnlinePayments/{gateway.Reference:D}", result.Headers.Location?.OriginalString);

        using var invalid = await browser.Send(HttpMethod.Get, "/Payments/VnPay/Return");
        Assert.Equal(HttpStatusCode.OK, invalid.StatusCode);
        var html = WebUtility.HtmlDecode(await invalid.Content.ReadAsStringAsync());
        Assert.Contains("Chưa hiển thị được kết quả thanh toán", html);
        Assert.Contains("Mở kỳ lưu trú của tôi", html);
        Assert.Contains("Mở lịch Spa của tôi", html);
        Assert.DoesNotContain("href=\"/Customer/OnlinePayments\"", html);
        Assert.DoesNotContain("VNPay Sandbox", html);
    }

    private sealed class GatewayStub : ISandboxGateway
    {
        public Guid Reference { get; } = Guid.NewGuid();
        public bool Enabled => true;
        public Uri PaymentUrl(Guid id, decimal amount, DateTime createdAtUtc, DateTime expiresAtUtc, string ip) =>
            throw new NotSupportedException();
        public GatewayReceipt? ReadCallback(IReadOnlyDictionary<string, string> fields) =>
            fields.ContainsKey("callback") ? new(Reference, 15000000, "00", "00", "123", null, new string('0', 64), "IPN") : null;
        public Task<GatewayReceipt?> Query(Guid id, DateTime createdAtUtc, string? transactionNo, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<GatewayReceipt?> Refund(Guid refundId, Guid originalId, DateTime originalCreatedAtUtc,
            string originalTransactionNo, decimal amount, bool full, CancellationToken ct) => throw new NotSupportedException();
    }
}
