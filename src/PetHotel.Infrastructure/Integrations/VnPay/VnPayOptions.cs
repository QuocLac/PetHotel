namespace PetHotel.Infrastructure.Integrations.VnPay;

public sealed class VnPayOptions
{
    public string? Environment { get; init; }
    public string? TmnCode { get; init; }
    public string? HashSecret { get; init; }
    public string? PaymentUrl { get; init; }
    public string ReturnUrl { get; init; } = "https://localhost:7204/Payments/VnPay/Return";
    public string MerchantIpAddress { get; init; } = "127.0.0.1";

    public bool HasLocalReturnUrl => Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var redirect) && redirect.IsLoopback;

    public bool IsSandbox => string.Equals(Environment, "SANDBOX", StringComparison.OrdinalIgnoreCase) &&
        TmnCode is { Length: 8 } && TmnCode.All(char.IsAsciiLetterOrDigit) &&
        !string.IsNullOrWhiteSpace(HashSecret) &&
        Uri.TryCreate(PaymentUrl, UriKind.Absolute, out var gateway) &&
        gateway.GetLeftPart(UriPartial.Path) is ("https://sandbox.vnpayment.vn/paymentv2/vpcpay.html" or
            "https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html") &&
        gateway.Query == "" && gateway.Fragment == "" &&
        Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var redirect) && redirect.Scheme == Uri.UriSchemeHttps &&
        redirect.AbsolutePath == "/Payments/VnPay/Return" && redirect.Query == "" && redirect.Fragment == "" &&
        redirect.UserInfo == "";
}
