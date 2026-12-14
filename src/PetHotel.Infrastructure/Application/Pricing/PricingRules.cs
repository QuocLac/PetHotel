using System.Data.SqlTypes;
using PetHotel.Infrastructure.Application.Inventory;
namespace PetHotel.Infrastructure.Application.Pricing;

public static class PricingRules
{
    public const decimal MaxMoney=999999999999999999m;
    public static bool Money(decimal v)=>v>=0&&v<=MaxMoney&&decimal.Truncate(v)==v;
    public static bool ValidRate(RateInput r,decimal min,decimal max)=>InventoryRules.Clean(r.Name,80,true)&&
        InventoryRules.Decimal2(r.Min)&&InventoryRules.Decimal2(r.Max)&&r.Min>=min&&r.Max<=max+.01m&&r.Min<r.Max&&
        Money(r.Base)&&(r.Shared is null||Money(r.Shared.Value)&&r.Shared<=r.Base)&&
        (r.Hourly is null || r.Hourly > 0 && Money(r.Hourly.Value) && r.Hourly <= r.Base && r.Hourly * 24 >= r.Base) &&
        (r.Base!=0&&r.Shared!=0||r.ConfirmZero)&&(r.Base!=0||InventoryRules.Clean(r.Reason,500,true)&&r.Reason!.Trim().Length>=10);
    // A published record can be scheduled or expired without being retired.
    public static string EffectiveStatus(bool active, DateOnly? from, DateOnly? to, DateOnly reference) =>
        !active ? "Đã ngừng" : from.HasValue && from.Value > reference ? "Chưa đến ngày áp dụng" :
        to.HasValue && to.Value < reference ? "Đã hết hiệu lực" : "Có hiệu lực";

    public static bool DateOverlap(DateOnly? af,DateOnly? at,DateOnly? bf,DateOnly? bt)=>(af??DateOnly.MinValue)<=(bt??DateOnly.MaxValue)&&(bf??DateOnly.MinValue)<=(at??DateOnly.MaxValue);
    public static bool RatesOverlap(RateRow a,RateRow b)=>a.Active&&b.Active&&a.TypeId==b.TypeId&&a.Min<b.Max&&b.Min<a.Max&&DateOverlap(a.From,a.To,b.From,b.To);
    public static RateLookupResult Lookup(RoomTypeConstraints? type,IReadOnlyList<RateRow> rows,RateLookupRequest request)
    {
        RateLookupResult Error(string status)=>new(status,request.TypeId,null,request.ArrivalDate,TypeVersion:type?.Version);
        if(request.WeightKg<=0||request.WeightKg>150||!InventoryRules.Decimal2(request.WeightKg))return Error("INVALID_INPUT");
        if(type is null)return Error("TYPE_UNAVAILABLE");
        if(request.WeightKg<type.MinWeightInclusive||request.WeightKg>type.MaxWeightInclusive)return Error("WEIGHT_OUTSIDE_TYPE");
        var matches=rows.Where(x=>x.Active&&x.TypeId==type.TypeId&&x.Min<=request.WeightKg&&request.WeightKg<x.Max&&x.From<=request.ArrivalDate&&(x.To is null||request.ArrivalDate<=x.To)).Take(2).ToArray();
        if(matches.Length!=1)return Error(matches.Length==0?"NO_RATE":"AMBIGUOUS_RATE");
        var r=matches[0];if(request.RequireSharing&&r.Shared is null)return Error("SHARED_PRICING_NOT_CONFIGURED");
        return new("FOUND",type.TypeId,r.Id,request.ArrivalDate,r.Base,r.Shared,type.Version);
    }
    // Integer hundredths and inclusive day-number cuts avoid epsilon and MaxValue overflows.
    public static IReadOnlyList<CoverageGap> Coverage(decimal min,decimal max,IReadOnlyList<RateRow> rows,DateOnly from,DateOnly? to=null)
    {
        var last=(to??DateOnly.MaxValue).DayNumber;
        var dates=new SortedSet<int>{from.DayNumber,last+1};
        foreach(var r in rows.Where(r=>r.Active)){if(r.From>=from&&r.From.DayNumber<=last)dates.Add(r.From.DayNumber);if(r.To is {} end&&end.DayNumber>=from.DayNumber&&end.DayNumber<last)dates.Add(end.DayNumber+1);}
        var weights=new SortedSet<decimal>{min,max+.01m};
        foreach(var r in rows.Where(r=>r.Active)){if(r.Min>min&&r.Min<=max)weights.Add(r.Min);if(r.Max>min&&r.Max<=max)weights.Add(r.Max);}
        var ds=dates.ToArray();var ws=weights.ToArray();var gaps=new List<CoverageGap>();
        for(var d=0;d<ds.Length-1;d++)for(var w=0;w<ws.Length-1;w++)
        {
            var day=DateOnly.FromDayNumber(ds[d]);var band=rows.Where(r=>r.Active&&r.Min<=ws[w]&&ws[w]<r.Max&&r.From<=day&&(r.To is null||day<=r.To)).ToArray();
            var kind=band.Length==0?"NO_RATE":band.Length>1?"AMBIGUOUS_RATE":band[0].Shared is null?"SHARING_GAP":null;
            if(kind is not null)gaps.Add(new(ws[w],ws[w+1],day,ds[d+1]-1==DateOnly.MaxValue.DayNumber?null:DateOnly.FromDayNumber(ds[d+1]-1),kind));
        }
        return gaps;
    }
    public static RateReplacement BuildReplacement(IReadOnlyList<RateRow> existing,Guid type,IReadOnlyList<RateInput> rows,DateOnly from,DateOnly? to,DateOnly today,decimal min,decimal max)
    {
        if(from<today||to<from||rows.Count is <1 or >20||rows.Any(r=>!ValidRate(r,min,max)))throw new ArgumentException("Biểu giá thay thế chưa hợp lệ.");
        var retire=new List<Guid>();var insert=new List<RateRow>();
        foreach(var r in existing.Where(r=>r.Active&&r.TypeId==type&&DateOverlap(r.From,r.To,from,to)))
        {
            retire.Add(r.Id);
            if(r.From<from)insert.Add(r with{Id=Guid.Empty,To=from.AddDays(-1)});
            if(to is {} end&&end<DateOnly.MaxValue&&(r.To is null||r.To>end))insert.Add(r with{Id=Guid.Empty,From=end.AddDays(1)});
        }
        insert.AddRange(rows.Select(r=>new RateRow(Guid.Empty,type,r.Name,r.Min,r.Max,r.Base,r.Shared,from,to,true) { Hourly = r.Hourly }));
        var resulting=existing.Where(r=>r.Active&&!retire.Contains(r.Id)).Concat(insert).ToArray();
        for(var a=0;a<resulting.Length;a++)for(var b=a+1;b<resulting.Length;b++)if(RatesOverlap(resulting[a],resulting[b]))throw new ArgumentException("Các khoảng giá bị chồng lấn.");
        return new(retire,insert);
    }
    public static RoomNightPriceResult Physical(IReadOnlyList<RoomNightSnapshotMember> members)
    {
        RoomNightPriceResult Bad(string status)=>new(status,null,[]);
        if(members.Count is <1 or >10||members.Select(x=>x.ItemId).Distinct().Count()!=members.Count||members.Any(x=>x.ItemId==Guid.Empty||x.CustomerId==Guid.Empty||x.BookingId==Guid.Empty)||members.Select(x=>x.CustomerId).Distinct().Count()!=1||members.Any(x=>!Money(x.QuotedBase)||x.QuotedShared is {} s&&(!Money(s)||s>x.QuotedBase)||x.WeightSnapshot<=0||x.WeightSnapshot>150||!InventoryRules.Decimal2(x.WeightSnapshot)))return Bad("INVALID_INPUT");
        if(members.Count>1&&members.Any(x=>x.QuotedShared is null))return Bad("SHARED_PRICING_NOT_CONFIGURED");
        var ordered=members.OrderByDescending(x=>x.QuotedBase).ThenBy(x=>x.ReviewedAtUtc??x.SubmittedAtUtc).ThenByDescending(x=>x.WeightSnapshot).ThenBy(x=>new SqlGuid(x.ItemId)).ToArray();
        var charges=ordered.Select((x,i)=>new RoomNightCharge(x.ItemId,i==0,i==0?x.QuotedBase:x.QuotedShared!.Value)).ToArray();
        var total=charges.Sum(x=>x.Amount);return total>MaxMoney?Bad("AMOUNT_OVERFLOW"):new("FOUND",total,charges);
    }
    public static readonly string[] Categories=["EARLY_CHECKIN","LATE_CHECKOUT","HOLIDAY_SURCHARGE","EXTRA_CARE","OTHER"];
    public static string CategoryLabel(string value)=>value switch{"EARLY_CHECKIN"=>"Nhận phòng sớm","LATE_CHECKOUT"=>"Trả phòng muộn","HOLIDAY_SURCHARGE"=>"Ngày lễ","EXTRA_CARE"=>"Chăm sóc bổ sung",_=>"Phụ thu khác"};
    public static string MethodLabel(string value)=>value switch{"FIXED_AMOUNT"=>"Số tiền cố định","PERCENT_OF_BASE_NIGHT"=>"Phần trăm giá phòng mỗi đêm","PER_HOUR"=>"Theo giờ",_=>"Cần kiểm tra"};
    public static string CoverageLabel(string value)=>value switch{"NO_RATE"=>"Chưa có mức giá","SHARING_GAP"=>"Chưa có giá ở cùng","AMBIGUOUS_RATE"=>"Các mức giá cần được rà soát",_=>"Cần kiểm tra biểu giá"};
    public static bool ValidSurcharge(SurchargeInput v)=>InventoryRules.Code(v.Code,50)&&InventoryRules.Clean(v.Name,150,true)&&Categories.Contains(v.Category)&&InventoryRules.Clean(v.Description,500,false,true)&&
        (v.Method is "FIXED_AMOUNT" or "PER_HOUR"?v.Flat is {} f&&Money(f)&&v.Percent is null:v.Method=="PERCENT_OF_BASE_NIGHT"&&v.Flat is null&&v.Percent is >0 and <=300&&InventoryRules.Decimal2(v.Percent.Value))&&
        (v.From is null||v.To is null||v.From<=v.To)&&(v.Start is null||v.End is null||v.Start<v.End)&&
        (v.Start is null||v.Start.Value.Ticks%TimeSpan.TicksPerSecond==0)&&(v.End is null||v.End.Value.Ticks%TimeSpan.TicksPerSecond==0);
    public static bool SurchargeOverlap(SurchargeInput a,SurchargeInput b)=>a.Category==b.Category&&DateOverlap(a.From,a.To,b.From,b.To)&&
        (a.Start?.Ticks??0)<(b.End?.Ticks??TimeSpan.TicksPerDay)&&(b.Start?.Ticks??0)<(a.End?.Ticks??TimeSpan.TicksPerDay);
}
