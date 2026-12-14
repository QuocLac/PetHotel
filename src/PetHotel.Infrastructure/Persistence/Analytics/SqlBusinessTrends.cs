using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Analytics;
using PetHotel.Infrastructure.Application.Workspaces;

namespace PetHotel.Infrastructure.Persistence.Analytics;

public sealed class SqlBusinessTrends(AppDbContext db, SqlBusinessAdmin admin, IDashboardReader? dashboards = null)
{
    private const int MaxCustomers = 25_000;
    private const int CampaignPageSize = 30;

    public async Task<BusinessTrends?> Read(WorkspaceActor actor, AnalyticsPeriod period, string service, CancellationToken ct)
    {
        if (service is not ("all" or "stay" or "spa") || !await admin.CanRead(actor, ct)) return null;
        var uses = ProgramUses(period, service);
        var programs = await (from hit in uses
                              join program in db.Set<Domain.BusinessPriceProgram>().AsNoTracking() on hit.Id equals program.Id
                              group hit by new { hit.Id, program.Name } into g
                              orderby g.Select(x => x.OrderId).Distinct().Count() descending, g.Key.Id
                              select new ProgramResult(g.Key.Id, g.Key.Name, g.Select(x => x.OrderId).Distinct().Count(),
                                  g.Select(x => x.CustomerId).Distinct().Count(), g.Sum(x => x.Effect)))
            .Take(100).ToArrayAsync(ct);
        var offers = service == "spa" ? [] : await (
            from hit in PromotionUses(period)
            join rule in db.PromotionCodes.AsNoTracking() on hit.Id equals rule.Id
            group hit by new { hit.Id, rule.Code, rule.Name, rule.BudgetVnd } into g
            orderby g.Count() descending, g.Key.Id
            select new PromotionResult(g.Key.Id, g.Key.Code, g.Key.Name, g.Count(), g.Select(x => x.CustomerId).Distinct().Count(),
                g.Sum(x => x.Effect), g.Sum(x => x.Revenue ?? 0), g.Key.BudgetVnd)).Take(100).ToArrayAsync(ct);
        if (offers.Length > 0)
        {
            var ids = offers.Select(o => o.Id).ToArray();
            var marketing = await db.Set<Domain.OperatingCost>().AsNoTracking()
                .Where(c => c.PromotionCodeId != null && ids.Contains(c.PromotionCodeId.Value) &&
                    c.IncurredOn >= period.From && c.IncurredOn <= period.To)
                .GroupBy(c => c.PromotionCodeId!.Value).Select(g => new { Id = g.Key, Amount = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.Id, x => x.Amount, ct);
            offers = offers.Select(o => marketing.TryGetValue(o.Id, out var amount) ? o with { MarketingCost = amount } : o).ToArray();
        }
        var (usage, cohorts, complete) = await Usage(period, service, ct);
        return new(period, service, programs, offers, usage, cohorts, complete)
        {
            UnitPrices = await TrackUnitPrices(period, service, ct),
            Retention = await Retention(period, service, ct),
            PriceCapacity = service == "spa" ? [] : await PriceCapacity(actor, period, ct)
        };
    }

    public async Task<CampaignOrderPage?> Detail(WorkspaceActor actor, AnalyticsPeriod period, string service, Guid id,
        bool promotion, int page, CancellationToken ct)
    {
        if (!await admin.CanRead(actor, ct)) return null;
        var name = promotion
            ? await db.PromotionCodes.AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).SingleOrDefaultAsync(ct)
            : await db.Set<Domain.BusinessPriceProgram>().AsNoTracking().Where(p => p.Id == id).Select(p => p.Name).SingleOrDefaultAsync(ct);
        if (name is null) return null;
        var source = promotion
            ? PromotionUses(period).Where(p => service != "spa")
            : ProgramUses(period, service);
        var rows = await source.Where(x => x.Id == id).GroupBy(x => new { x.OrderId, x.Source, x.At })
            .OrderByDescending(g => g.Key.At).ThenBy(g => g.Key.OrderId)
            .Skip((page - 1) * CampaignPageSize).Take(CampaignPageSize + 1)
            .Select(g => new CampaignOrder(g.Key.OrderId, g.Key.Source, g.Key.At, g.Sum(x => x.Effect),
                g.Max(x => x.Revenue))).ToArrayAsync(ct);
        return new(period, service, id, promotion, name, page, rows.Length > CampaignPageSize, rows.Take(CampaignPageSize).ToArray());
    }

    private async Task<(CustomerUsage, CustomerCohort[], bool)> Usage(AnalyticsPeriod period, string service, CancellationToken ct)
    {
        var start = period.StartUtc;
        var end = period.EndUtc;
        var hotel = RecognizedServices.Hotel(db, start, end);
        var spa = RecognizedServices.Spa(db, start, end);
        var selected = service switch { "stay" => hotel, "spa" => spa, _ => hotel.Concat(spa) };
        var customers = await selected.Where(x => !x.IsAdjustment).GroupBy(x => x.CustomerId).OrderBy(g => g.Key)
            .Select(g => new
            {
                Id = g.Key, FirstInPeriod = g.Min(x => x.DateUtc), Visits = g.Count(), Amount = g.Sum(x => x.Net),
                Stay = g.Any(x => x.Service == Domain.CostService.Stay), Spa = g.Any(x => x.Service == Domain.CostService.Spa)
            }).Take(MaxCustomers + 1).ToArrayAsync(ct);
        if (customers.Length > MaxCustomers) return (new(0, 0, 0, 0, 0, 0), [], false);

        var firstStay = db.Bookings.AsNoTracking().Where(x => x.BookingStatus == "CHECKED_OUT" && x.ActualCheckOutAtUtc < start);
        var firstSpa = db.Set<Domain.GroomingAppointment>().AsNoTracking().Where(x => x.BookingAddonItemId == null &&
            (x.Status == Domain.GroomingStatus.Completed || x.Status == Domain.GroomingStatus.Interrupted) && x.HandedOverAtUtc < start);
        var firstHotelQuery = from b in firstStay where selected.Any(x => !x.IsAdjustment && x.CustomerId == b.CustomerId)
                              group b by b.CustomerId into g select new { Id = g.Key, At = g.Min(x => x.ActualCheckOutAtUtc) };
        var firstSpaQuery = from a in firstSpa where selected.Any(x => !x.IsAdjustment && x.CustomerId == a.CustomerId)
                            group a by a.CustomerId into g select new { Id = g.Key, At = g.Min(x => x.HandedOverAtUtc) };
        var history = new Dictionary<Guid, DateTime>();
        if (service != "spa")
            foreach (var row in await firstHotelQuery.ToArrayAsync(ct)) history[row.Id] = row.At!.Value;
        if (service != "stay")
            foreach (var row in await firstSpaQuery.ToArrayAsync(ct))
                if (!history.TryGetValue(row.Id, out var earlier) || earlier > row.At)
                    history[row.Id] = row.At!.Value;
        var cohorts = customers.GroupBy(x => OperatingCostRules.MonthOf(DateOnly.FromDateTime(
                history.GetValueOrDefault(x.Id, x.FirstInPeriod).AddHours(7))))
            .OrderByDescending(g => g.Key).Select(g => new CustomerCohort(g.Key, g.Count(),
                g.Count(x => history.ContainsKey(x.Id)))).Take(12).ToArray();
        return (new(customers.Length, customers.Length - history.Count, history.Count,
            customers.Count(x => x.Stay && x.Spa), customers.Sum(x => x.Visits), customers.Sum(x => x.Amount)), cohorts, true);
    }

    private async Task<IReadOnlyList<RoomPriceCapacityPoint>> PriceCapacity(WorkspaceActor actor,
        AnalyticsPeriod period, CancellationToken ct)
    {
        if (dashboards is null || period.Days > RoomPriceCapacityRules.MaximumDays) return [];
        var capacity = await dashboards.RoomCapacityDays(actor, period, ct);
        if (capacity.Count == 0) return [];
        var now = admin.UtcNow;
        // Align billed overnight room-nights with their actual StayDate, not
        // checkout date. Exclude hourly/timed lines, add-ons, and shared-pet lines.
        var prices = await (from line in db.BookingChargeLines.AsNoTracking()
                            join booking in db.Bookings.AsNoTracking() on line.BookingId equals booking.Id
                            where line.IsActive && line.LineType == "ROOM_BASE" && line.StayDate != null &&
                                line.StayDate >= period.From && line.StayDate <= period.To &&
                                booking.TimedDepartureLocal == null && booking.BookingStatus == "CHECKED_OUT" &&
                                booking.ActualCheckOutAtUtc <= now
                            group line by line.StayDate!.Value into g
                            select new RoomNightPrice(g.Key, g.Sum(x => x.LineAmount), g.Sum(x => x.Quantity)))
            .ToArrayAsync(ct);
        return RoomPriceCapacityRules.Pair(prices, capacity);
    }

    private async Task<CohortRetention?> Retention(AnalyticsPeriod period, string service, CancellationToken ct)
    {
        var window = RetentionRules.Build(period.From, period.To, admin.Today, []);
        if (window is null) return null;
        var first = AnalyticsPeriod.AtHotelMidnight(window.FromMonth);
        var end = AnalyticsPeriod.AtHotelMidnight(window.EndExclusive);

        // First service is calculated over all history before the observation cutoff,
        // not only among customers who returned in the selected reporting window.
        // Group in SQL: at most one row per cohort/activity month combination.
        var rows = await db.Database.SqlQuery<RetentionSqlRow>($"""
            SELECT p.FirstMonth, p.ActivityMonth, COUNT(DISTINCT p.CustomerId) AS Customers
            FROM (
                SELECT h.CustomerId,
                    DATEFROMPARTS(YEAR(DATEADD(hour, 7, h.FirstAt)), MONTH(DATEADD(hour, 7, h.FirstAt)), 1) AS FirstMonth,
                    DATEFROMPARTS(YEAR(DATEADD(hour, 7, h.AtUtc)), MONTH(DATEADD(hour, 7, h.AtUtc)), 1) AS ActivityMonth
                FROM (
                    SELECT v.CustomerId, v.AtUtc, MIN(v.AtUtc) OVER (PARTITION BY v.CustomerId) AS FirstAt
                    FROM (
                        SELECT b.CustomerId, b.ActualCheckOutAtUtc AS AtUtc
                        FROM dbo.Booking b
                        WHERE {service} <> N'spa' AND b.BookingStatus = N'CHECKED_OUT' AND b.ActualCheckOutAtUtc < {end}
                        UNION ALL
                        SELECT a.CustomerId, a.HandedOverAtUtc AS AtUtc
                        FROM dbo.GroomingAppointment a
                        WHERE {service} <> N'stay' AND a.BookingAddonItemId IS NULL
                            AND a.Status IN (N'Completed', N'Interrupted') AND a.HandedOverAtUtc < {end}
                    ) v
                ) h
                WHERE h.FirstAt >= {first} AND h.AtUtc >= {first}
            ) p
            GROUP BY p.FirstMonth, p.ActivityMonth
            """).ToArrayAsync(ct);
        return RetentionRules.Build(period.From, period.To, admin.Today,
            rows.Select(row => new RetentionObservation(row.FirstMonth, row.ActivityMonth, row.Customers)));
    }

    private sealed class RetentionSqlRow
    {
        public DateOnly FirstMonth { get; init; }
        public DateOnly ActivityMonth { get; init; }
        public int Customers { get; init; }
    }

    private IQueryable<CampaignUse> PromotionUses(AnalyticsPeriod period) =>
        from r in db.PromotionRedemptions.AsNoTracking()
        join b in db.Bookings.AsNoTracking() on r.BookingId equals b.Id
        where r.RedemptionStatus == "APPLIED" && b.BookingStatus == "CHECKED_OUT" &&
            b.ActualCheckOutAtUtc >= period.StartUtc && b.ActualCheckOutAtUtc < period.EndUtc
        select new CampaignUse
        {
            Id = r.PromotionCodeId, OrderId = b.Id, CustomerId = b.CustomerId, Source = "stay",
            At = b.ActualCheckOutAtUtc!.Value, Effect = r.DiscountAmountSnapshot, Revenue = b.FinalTotalAmount
        };

    private IQueryable<CampaignUse> ProgramUses(AnalyticsPeriod period, string service)
    {
        var start = period.StartUtc;
        var end = period.EndUtc;
        var hotel = db.Database.SqlQuery<CampaignUse>($"""
            SELECT j.ProgramId AS Id, b.Id AS OrderId, b.CustomerId, CAST('stay' AS nvarchar(4)) AS Source,
                b.ActualCheckOutAtUtc AS At,
                CAST((j.AfterPrice - j.BeforePrice) * c.Quantity AS decimal(28,0)) AS Effect,
                CAST(NULL AS decimal(18,0)) AS Revenue
            FROM dbo.BookingChargeLine c
            INNER JOIN dbo.Booking b ON b.Id = c.BookingId
            CROSS APPLY OPENJSON(CASE WHEN ISJSON(c.PriceSnapshot) = 1 THEN c.PriceSnapshot END, '$.Programs')
                WITH (ProgramId uniqueidentifier '$.Id', BeforePrice decimal(18,0) '$.Before', AfterPrice decimal(18,0) '$.After') j
            WHERE c.IsActive = 1 AND b.BookingStatus = N'CHECKED_OUT'
                AND b.ActualCheckOutAtUtc >= {start} AND b.ActualCheckOutAtUtc < {end}
                AND j.ProgramId IS NOT NULL AND j.BeforePrice IS NOT NULL AND j.AfterPrice IS NOT NULL
            """);
        var spa = db.Database.SqlQuery<CampaignUse>($"""
            SELECT j.ProgramId AS Id, a.Id AS OrderId, a.CustomerId, CAST('spa' AS nvarchar(4)) AS Source,
                a.HandedOverAtUtc AS At, CAST(j.AfterPrice - j.BeforePrice AS decimal(28,0)) AS Effect,
                CAST(NULL AS decimal(18,0)) AS Revenue
            FROM dbo.GroomingLine l
            INNER JOIN dbo.GroomingAppointment a ON a.Id = l.AppointmentId
            CROSS APPLY OPENJSON(CASE WHEN ISJSON(l.PriceSnapshot) = 1 THEN l.PriceSnapshot END, '$.Programs')
                WITH (ProgramId uniqueidentifier '$.Id', BeforePrice decimal(18,0) '$.Before', AfterPrice decimal(18,0) '$.After') j
            WHERE l.Status = N'Completed' AND a.BookingAddonItemId IS NULL AND a.Status IN (N'Completed', N'Interrupted')
                AND a.HandedOverAtUtc >= {start} AND a.HandedOverAtUtc < {end}
                AND j.ProgramId IS NOT NULL AND j.BeforePrice IS NOT NULL AND j.AfterPrice IS NOT NULL
            """);
        return service switch { "stay" => hotel, "spa" => spa, _ => hotel.Concat(spa) };
    }

    private async Task<UnitPriceDay[]> TrackUnitPrices(AnalyticsPeriod period, string service, CancellationToken ct)
    {
        var start = period.StartUtc;
        var end = period.EndUtc;
        var rows = new List<UnitPriceObservation>();
        if (service != "spa")
            rows.AddRange(await db.Database.SqlQuery<UnitPriceObservation>($"""
                SELECT CONVERT(date, DATEADD(hour, 7, b.ActualCheckOutAtUtc)) AS Day, N'stay' AS Service,
                    SUM(j.BaseAmount * c.Quantity) AS BaseTotal, SUM(c.LineAmount) AS FinalTotal, SUM(c.Quantity) AS Units
                FROM dbo.BookingChargeLine c
                INNER JOIN dbo.Booking b ON b.Id = c.BookingId
                CROSS APPLY OPENJSON(CASE WHEN ISJSON(c.PriceSnapshot) = 1 THEN c.PriceSnapshot END)
                    WITH (BaseAmount decimal(18,0) '$.Original') j
                WHERE c.IsActive = 1 AND c.LineType = N'ROOM_BASE' AND c.StayDate IS NOT NULL AND b.BookingStatus = N'CHECKED_OUT'
                    AND b.ActualCheckOutAtUtc >= {start} AND b.ActualCheckOutAtUtc < {end} AND j.BaseAmount IS NOT NULL
                GROUP BY CONVERT(date, DATEADD(hour, 7, b.ActualCheckOutAtUtc))
                """).ToArrayAsync(ct));
        if (service != "stay")
            rows.AddRange(await db.Database.SqlQuery<UnitPriceObservation>($"""
                SELECT CONVERT(date, DATEADD(hour, 7, a.HandedOverAtUtc)) AS Day, N'spa' AS Service,
                    SUM(j.BaseAmount) AS BaseTotal, SUM(l.Price) AS FinalTotal, CAST(COUNT_BIG(*) AS decimal(18,2)) AS Units
                FROM dbo.GroomingLine l
                INNER JOIN dbo.GroomingAppointment a ON a.Id = l.AppointmentId
                CROSS APPLY OPENJSON(CASE WHEN ISJSON(l.PriceSnapshot) = 1 THEN l.PriceSnapshot END)
                    WITH (BaseAmount decimal(18,0) '$.Original') j
                WHERE l.Status = N'Completed' AND a.Status IN (N'Completed', N'Interrupted') AND a.BookingAddonItemId IS NULL
                    AND a.HandedOverAtUtc >= {start} AND a.HandedOverAtUtc < {end} AND j.BaseAmount IS NOT NULL
                GROUP BY CONVERT(date, DATEADD(hour, 7, a.HandedOverAtUtc))
                """).ToArrayAsync(ct));
        return rows.OrderBy(x => x.Day).Select(x => new UnitPriceDay(x.Day, x.Service, x.BaseTotal, x.FinalTotal, x.Units)).ToArray();
    }

    private sealed class UnitPriceObservation
    {
        public DateOnly Day { get; init; }
        public string Service { get; init; } = "";
        public decimal BaseTotal { get; init; }
        public decimal FinalTotal { get; init; }
        public decimal Units { get; init; }
    }

    private sealed class CampaignUse
    {
        public Guid Id { get; init; }
        public Guid OrderId { get; init; }
        public Guid CustomerId { get; init; }
        public string Source { get; init; } = "";
        public DateTime At { get; init; }
        public decimal Effect { get; init; }
        public decimal? Revenue { get; init; }
    }
}
