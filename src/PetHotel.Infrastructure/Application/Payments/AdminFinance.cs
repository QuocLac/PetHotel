namespace PetHotel.Infrastructure.Application.Payments;

public sealed record FinanceFilter(string? Search = null, string? Service = null, string? Method = null,
    string? Work = null, DateOnly? From = null, DateOnly? To = null, int Page = 1)
{
    public static FinanceFilter Normalize(FinanceFilter input)
    {
        static string? Pick(string? value, params string[] allowed) =>
            allowed.Contains(value, StringComparer.Ordinal) ? value : null;
        var search = input.Search?.Trim();
        if (search?.Length > 100) search = search[..100];
        var from = input.From; var to = input.To;
        if (from > to) (from, to) = (to, from);
        return new(string.IsNullOrWhiteSpace(search) ? null : search, Pick(input.Service, "stay", "spa"),
            Pick(input.Method, "online", "transfer", "cash"), Pick(input.Work, "attention", "confirmed", "refund", "closed"),
            from is { Year: >= 2000 and <= 2099 } ? from : null,
            to is { Year: >= 2000 and <= 2099 } ? to : null, Math.Clamp(input.Page, 1, 100));
    }
}

public sealed class FinanceRow
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }
    public Guid? OnlinePaymentId { get; init; }
    public string Customer { get; init; } = "";
    public string OrderLabel { get; init; } = "";
    public string Code { get; init; } = "";
    public string? Reference { get; init; }
    public string Service { get; init; } = "";
    public string Method { get; init; } = "";
    public bool IsRefund { get; init; }
    public decimal Amount { get; init; }
    public string Status { get; init; } = "";
    public string Work { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; }
}

public sealed record FinancePage(FinanceFilter Filter, FinanceRow[] Rows, int Attention, int Confirmed,
    int Refunds, int Closed, int Total, int FilteredTotal, int PageSize)
{
    public int Pages => Math.Max(1, Math.Min(100, (FilteredTotal + PageSize - 1) / PageSize));
}

public interface IAdminFinanceReader
{
    Task<FinancePage?> Read(PaymentActor actor, FinanceFilter filter, CancellationToken ct);
}
