using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PetHotel.Infrastructure.Application.Payments;

namespace PetHotel.Infrastructure.Integrations.VnPay;

public sealed class VnPaySandboxGateway(HttpClient http, VnPayOptions options, TimeProvider clock) : ISandboxGateway
{
    private string Api => new Uri(new Uri(options.PaymentUrl!), "/merchant_webapi/api/transaction").AbsoluteUri;
    private static readonly string[] QueryFields = ["vnp_RequestId", "vnp_Version", "vnp_Command", "vnp_TmnCode",
        "vnp_TxnRef", "vnp_TransactionDate", "vnp_CreateDate", "vnp_IpAddr", "vnp_OrderInfo"];
    private static readonly string[] RefundFields = ["vnp_RequestId", "vnp_Version", "vnp_Command", "vnp_TmnCode",
        "vnp_TransactionType", "vnp_TxnRef", "vnp_Amount", "vnp_TransactionNo", "vnp_TransactionDate",
        "vnp_CreateBy", "vnp_CreateDate", "vnp_IpAddr", "vnp_OrderInfo"];
    private static readonly string[] ResponseFields = ["vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message",
        "vnp_TmnCode", "vnp_TxnRef", "vnp_Amount", "vnp_BankCode", "vnp_PayDate", "vnp_TransactionNo",
        "vnp_TransactionType", "vnp_TransactionStatus", "vnp_OrderInfo"];

    public bool Enabled => options.IsSandbox;

    public Uri PaymentUrl(Guid id, decimal amount, DateTime createdAtUtc, DateTime expiresAtUtc, string ip)
    {
        if (!Enabled) throw new InvalidOperationException("VNPAY Sandbox is not configured.");
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = "2.1.0", ["vnp_Command"] = "pay", ["vnp_TmnCode"] = options.TmnCode!,
            ["vnp_Amount"] = Minor(amount), ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = id.ToString("N"), ["vnp_OrderInfo"] = "Thanh toan MyPet " + id.ToString("N"),
            ["vnp_OrderType"] = "other", ["vnp_Locale"] = "vn", ["vnp_ReturnUrl"] = options.ReturnUrl,
            ["vnp_IpAddr"] = Ip(ip), ["vnp_CreateDate"] = VietnamDate(createdAtUtc), ["vnp_ExpireDate"] = VietnamDate(expiresAtUtc)
        };
        var unsigned = FormEncode(fields);
        return new Uri($"{options.PaymentUrl}?{unsigned}&vnp_SecureHash={Sign(unsigned)}");
    }

    public GatewayReceipt? ReadCallback(IReadOnlyDictionary<string, string> fields)
    {
        if (!Enabled || fields.Count is < 7 or > 25 || fields.Any(x => x.Key.Length > 40 || x.Value.Length > 600))
            return null;
        var unsigned = FormEncode(fields);
        return Authentic(unsigned, fields.GetValueOrDefault("vnp_SecureHash"))
            ? Read(fields, "IPN", unsigned) : null;
    }

    public Task<GatewayReceipt?> Query(Guid id, DateTime createdAtUtc, string? transactionNo, CancellationToken ct)
    {
        var fields = ApiFields(Guid.NewGuid(), id, createdAtUtc, "querydr");
        if (transactionNo is not null) fields["vnp_TransactionNo"] = transactionNo;
        return Send(fields, QueryFields, "QUERYDR", ct);
    }

    public Task<GatewayReceipt?> Refund(Guid refundId, Guid originalId, DateTime originalCreatedAtUtc,
        string originalTransactionNo, decimal amount, bool full, CancellationToken ct)
    {
        var fields = ApiFields(refundId, originalId, originalCreatedAtUtc, "refund");
        fields["vnp_Amount"] = Minor(amount);
        fields["vnp_TransactionType"] = full ? "02" : "03";
        fields["vnp_TransactionNo"] = originalTransactionNo;
        fields["vnp_CreateBy"] = "MyPet Sandbox";
        return Send(fields, RefundFields, "REFUND", ct);
    }

    private Dictionary<string, string> ApiFields(Guid requestId, Guid reference, DateTime originalCreatedAtUtc, string command) =>
        new(StringComparer.Ordinal)
        {
            ["vnp_RequestId"] = requestId.ToString("N"), ["vnp_Version"] = "2.1.0", ["vnp_Command"] = command,
            ["vnp_TmnCode"] = options.TmnCode ?? "", ["vnp_TxnRef"] = reference.ToString("N"),
            ["vnp_TransactionDate"] = VietnamDate(originalCreatedAtUtc),
            ["vnp_CreateDate"] = VietnamDate(clock.GetUtcNow().UtcDateTime), ["vnp_IpAddr"] = Ip(options.MerchantIpAddress),
            ["vnp_OrderInfo"] = "MyPet Sandbox " + requestId.ToString("N")
        };

    private async Task<GatewayReceipt?> Send(Dictionary<string, string> fields, string[] order, string source, CancellationToken ct)
    {
        if (!Enabled) return null;
        var expectedCommand = fields["vnp_Command"];
        fields["vnp_SecureHash"] = Sign(Join(fields, order));
        try
        {
            using var response = await http.PostAsJsonAsync(Api, fields, ct);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return null;
            var data = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var part in json.RootElement.EnumerateObject())
            {
                var value = part.Value.ValueKind switch
                {
                    JsonValueKind.String => part.Value.GetString()!,
                    JsonValueKind.Number => part.Value.GetRawText(),
                    _ => ""
                };
                if (value.Length > 600 || !data.TryAdd(part.Name, value)) return null;
            }
            if (data.GetValueOrDefault("vnp_Command") != expectedCommand ||
                data.GetValueOrDefault("vnp_TxnRef") != fields["vnp_TxnRef"]) return null;
            if (source == "REFUND" && data.GetValueOrDefault("vnp_OrderInfo") != fields["vnp_OrderInfo"]) return null;
            var checksum = Join(data, ResponseFields);
            if (source == "QUERYDR")
                checksum += "|" + data.GetValueOrDefault("vnp_PromotionCode") + "|" + data.GetValueOrDefault("vnp_PromotionAmount");
            return Authentic(checksum, data.GetValueOrDefault("vnp_SecureHash")) ? Read(data, source, checksum) : null;
        }
        catch (HttpRequestException) { return null; }
        catch (JsonException) { return null; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
    }

    private GatewayReceipt? Read(IReadOnlyDictionary<string, string> fields, string source, string payload)
    {
        if (!string.Equals(fields.GetValueOrDefault("vnp_TmnCode"), options.TmnCode, StringComparison.Ordinal) ||
            !Guid.TryParseExact(fields.GetValueOrDefault("vnp_TxnRef"), "N", out var id) ||
            !long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ||
            amount <= 0 || fields.GetValueOrDefault("vnp_ResponseCode") is not { Length: 2 } response ||
            fields.GetValueOrDefault("vnp_TransactionStatus") is not { Length: 2 } status)
            return null;
        if (fields.TryGetValue("vnp_CurrCode", out var currency) && currency != "VND") return null;
        var payDate = DateTime.TryParseExact(fields.GetValueOrDefault("vnp_PayDate"), "yyyyMMddHHmmss",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            && local.Year is >= 2000 and <= 2100 ? DateTime.SpecifyKind(local.AddHours(-7), DateTimeKind.Utc) : (DateTime?)null;
        return new(id, amount, response, status, fields.GetValueOrDefault("vnp_TransactionNo"), payDate,
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(payload))), source,
            fields.GetValueOrDefault("vnp_TransactionType"));
    }

    private static string FormEncode(IReadOnlyDictionary<string, string> fields) => string.Join("&", fields
        .Where(x => x.Key.StartsWith("vnp_", StringComparison.Ordinal) && x.Key is not ("vnp_SecureHash" or "vnp_SecureHashType")
            && !string.IsNullOrEmpty(x.Value)).OrderBy(x => x.Key, StringComparer.Ordinal)
        .Select(x => $"{WebUtility.UrlEncode(x.Key)}={WebUtility.UrlEncode(x.Value)}"));

    private static string Join(IReadOnlyDictionary<string, string> fields, string[] order) =>
        string.Join("|", order.Select(key => fields.GetValueOrDefault(key) ?? ""));
    private string Sign(string data) => Convert.ToHexString(HMACSHA512.HashData(
        Encoding.UTF8.GetBytes(options.HashSecret!), Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    private bool Authentic(string data, string? signature)
    {
        if (signature?.Length != 128) return false;
        Span<byte> actual = stackalloc byte[64];
        return Convert.FromHexString(signature.AsSpan(), actual, out var consumed, out var written) == System.Buffers.OperationStatus.Done &&
            consumed == 128 && written == 64 && CryptographicOperations.FixedTimeEquals(actual, Convert.FromHexString(Sign(data)));
    }

    private static string VietnamDate(DateTime utc) => utc.AddHours(7).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    private static string Minor(decimal amount) => (amount * 100).ToString("0", CultureInfo.InvariantCulture);
    private static string Ip(string? value) => IPAddress.TryParse(value, out var parsed) && !IPAddress.IsLoopback(parsed)
        ? (parsed.IsIPv4MappedToIPv6 ? parsed.MapToIPv4() : parsed).ToString() : "127.0.0.1";
}
