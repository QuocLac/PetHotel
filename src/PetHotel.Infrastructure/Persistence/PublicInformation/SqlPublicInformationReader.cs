using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Infrastructure.Persistence.PublicInformation;

public sealed class SqlPublicInformationReader(AppDbContext db, PublicContentApproval approval, IHostEnvironment environment) : IPublicInformationReader
{
    private static bool Legal(string code) => code is "PRIVACY_POLICY" or "MARKETING_CONSENT_TERMS";
    private bool Released(PolicyFaqEntry row) => row.IsPublished && row.ApprovedAtUtc is not null
        && (Legal(row.EntryCode) || !string.IsNullOrWhiteSpace(approval.ApprovalRecord) && approval.Policies.Any(p => p.EntryCode == row.EntryCode
            && (PublicInformationRules.Matches(row, p) || !row.IsCurrentVersion && row.VersionTag != p.VersionTag)));
    private static PublicPolicy Map(PolicyFaqEntry p) => new(p.EntryCode, p.VersionTag, p.TitleOrQuestion,
        p.ApprovedBodyOrAnswer, p.Category, p.ContentType, p.ApprovedAtUtc, p.IsCurrentVersion);
    public async Task<PublicInformationSnapshot> Read(CancellationToken ct = default)
    {
        var row = await db.HotelProfileSettings.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, ct);
        var entries = await db.PolicyFaqEntries.AsNoTracking().Where(x => x.IsCurrentVersion && x.IsPublished)
            .OrderBy(x => x.SortOrder).ThenBy(x => x.EntryCode).ToArrayAsync(ct);
        var policies = entries.Where(Released).Select(Map).ToArray();
        var purpose = policies.SingleOrDefault(x => x.Code == approval.PurposeCode && x.ContentType == "SERVICE_POLICY" && x.Category == "PRIVACY");
        var hotel = PublicInformationRules.Present(row, approval, environment.IsDevelopment());
        return new(hotel, policies, purpose, approval.SupportedChannels.Where(x => x is "PHONE_CALL" or "EMAIL"
            || x == "ZALO" && hotel?.ZaloHref is not null).Distinct().ToArray());
    }
    public async Task<PublicPolicy?> Policy(string code, string? version = null, CancellationToken ct = default)
    {
        if (!PublicInformationRules.ValidPolicyCode(code) || version is not null && !PublicInformationRules.ValidVersion(version)) return null;
        var query = db.PolicyFaqEntries.AsNoTracking().Where(x => x.EntryCode == code && x.IsPublished);
        query = version is null ? query.Where(x => x.IsCurrentVersion) : query.Where(x => x.VersionTag == version);
        var p = await query.SingleOrDefaultAsync(ct); return p is not null && Released(p) ? Map(p) : null;
    }
}
