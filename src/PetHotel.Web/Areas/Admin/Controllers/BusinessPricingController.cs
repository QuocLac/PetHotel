using Microsoft.AspNetCore.Mvc;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Pricing;
using PetHotel.Web.Areas.Admin.Models.Business;

namespace PetHotel.Web.Areas.Admin.Controllers;

[Route("Admin/BusinessPricing"), RequestSizeLimit(64_000)]
public sealed class BusinessPricingController(SqlBusinessPricing pricing, SqlPromotionManagement promotions) : BusinessWorkspaceController
{
    private const string Home = "/Admin/BusinessPricing";
    private const string Offers = Home + "/Promotions";

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct, int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > 500) return BadRequest();
        var data = await pricing.Read(Actor, page, ct);
        return data is null ? Forbid() : View(data);
    }

    [HttpGet("New")]
    public async Task<IActionResult> New(CancellationToken ct)
    {
        var data = await pricing.Read(Actor, 1, ct);
        return data is null ? Forbid() : View(data);
    }

    [HttpPost("Draft")]
    public async Task<IActionResult> Draft([FromForm] PriceProgramForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid || !form.DaysValid || !form.ScopeValid) return InvalidForm(Home + "/New");
        var result = await pricing.Draft(Actor, form.RequestId, form.ToProgram(), ct);
        return AfterWrite(result, "Đã lưu bản nháp. Hãy kiểm tra giá trước khi công bố.",
            result.Success ? $"{Home}/Program/{result.Id}" : Home + "/New");
    }

    [HttpGet("Program/{id:guid}")]
    public async Task<IActionResult> Program(Guid id, CancellationToken ct)
    {
        try
        {
            var preview = await pricing.Preview(Actor, id, ct);
            return preview is null ? NotFound() : View(preview);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [HttpPost("Program/{id:guid}/Publish")]
    public async Task<IActionResult> Publish(Guid id, CancellationToken ct) =>
        AfterWrite(await pricing.Publish(Actor, id, ct), "Đã công bố chương trình giá.", $"{Home}/Program/{id}");

    [HttpPost("Program/{id:guid}/Stop")]
    public async Task<IActionResult> Stop(Guid id, [FromForm] string? reason, CancellationToken ct) =>
        AfterWrite(await pricing.Stop(Actor, id, reason, ct), "Đã ngừng áp dụng chương trình.", $"{Home}/Program/{id}");

    [HttpPost("Rate")]
    public async Task<IActionResult> Rate([FromForm] RateRevisionForm form, CancellationToken ct)
    {
        var key = form.Key.Split('/', 2);
        if (!ModelState.IsValid || key.Length != 2 || !Enum.TryParse<PriceService>(key[0], out var service) ||
            !Guid.TryParse(key[1], out var id)) return InvalidForm(Home + "#versions");
        return AfterWrite(await pricing.PublishRate(Actor, form.RequestId, service, id, form.From, form.To, form.Amount, form.Reason, ct),
            "Đã công bố phiên bản giá.", Home + "#versions");
    }

    [HttpGet("Promotions")]
    public async Task<IActionResult> Promotions(CancellationToken ct, int page = 1)
    {
        if (!ModelState.IsValid || page is < 1 or > 500) return BadRequest();
        var data = await promotions.Read(Actor, page, ct);
        return data is null ? Forbid() : View(data);
    }

    [HttpPost("Promotions")]
    public async Task<IActionResult> PublishPromotion([FromForm] PromotionForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return InvalidForm(Offers);
        return AfterWrite(await promotions.Publish(Actor, form.RequestId, form.ToInput(), ct), "Đã công bố mã ưu đãi.", Offers);
    }

    [HttpPost("Promotions/{id:guid}/Stop")]
    public async Task<IActionResult> StopPromotion(Guid id, [FromForm] string? reason, CancellationToken ct) =>
        AfterWrite(await promotions.Stop(Actor, id, reason, ct), "Đã ngừng áp dụng mã ưu đãi.", Offers);
}
