using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence.Catalog;
using PetHotel.Infrastructure.Persistence.Inventory;
namespace PetHotel.Infrastructure.Persistence.Pricing;

public static class PricingReadQueries
{
    public static RateRow Data(RoomPricingTier r)=>new(r.Id,r.RoomTypeId,r.TierName,r.MinWeightKg,r.MaxWeightKg,r.PricePerNightVnd,r.AdditionalPetPricePerNightVnd,r.EffectiveFrom,r.EffectiveTo,r.IsActive) { Hourly = r.PricePerHourVnd };
    public static SurchargeInput Input(SurchargeRule s)=>new(s.Code,s.Name,s.RuleCategory,s.CalculationMethod,s.FlatAmountVnd,s.RatePercent,s.AppliesFromDate,s.AppliesToDate,s.TriggerTimeStart,s.TriggerTimeEnd,s.Description,s.IsPubliclyListed);
    public static async Task<RateLookupResult> Lookup(AppDbContext db,RateLookupRequest request,CancellationToken ct)
    {
        var type=await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==request.TypeId&&x.IsActive,ct);
        if(type is not null&&!await CatalogQueries.Public(db,type,ct))type=null;
        var tiers=await db.RoomPricingTiers.AsNoTracking().Where(x=>x.RoomTypeId==request.TypeId&&x.IsActive&&x.MinWeightKg<=request.WeightKg&&request.WeightKg<x.MaxWeightKg&&x.EffectiveFrom<=request.ArrivalDate&&(x.EffectiveTo==null||request.ArrivalDate<=x.EffectiveTo)).Take(2).ToArrayAsync(ct);
        return PricingRules.Lookup(type is null?null:SqlInventoryService.Constraints(type),tiers.Select(Data).ToArray(),request);
    }
}
public sealed class SqlPricingService(IServiceScopeFactory scopes,InventoryWriteScope writes,TimeProvider time):IPricingAdminService,IPriceLookupReader,ISurchargeScheduleReader
{
    private static InventoryResult Invalid(string message="Biểu giá chưa hợp lệ.")=>new(422,message);
    private static bool Reason(string value)=>InventoryRules.Clean(value,500,true,true)&&value.Trim().Length>=10;
    public async Task<RateLookupResult> Lookup(RateLookupRequest request,CancellationToken ct=default)
    {
        for(var attempt=0;attempt<2;attempt++)
        {
            await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var before=await db.RoomTypes.AsNoTracking().Where(x=>x.Id==request.TypeId).Select(x=>x.RowVersion).SingleOrDefaultAsync(ct);
            if(before is null)return new("TYPE_UNAVAILABLE",request.TypeId,null,request.ArrivalDate);
            var result=await PricingReadQueries.Lookup(db,request,ct);
            var after=await db.RoomTypes.AsNoTracking().Where(x=>x.Id==request.TypeId).Select(x=>x.RowVersion).SingleAsync(ct);
            if(before.SequenceEqual(after))return result;
        }
        return new("CATALOG_CHANGED",request.TypeId,null,request.ArrivalDate);
    }
    public async Task<PricingPage?> Rates(InventoryActor actor,Guid typeId,DateOnly? date=null,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();if(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct))throw new UnauthorizedAccessException();
        var type=await db.RoomTypes.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==typeId,ct);if(type is null)return null;
        var rows=(await db.RoomPricingTiers.AsNoTracking().Where(x=>x.RoomTypeId==typeId).OrderBy(x=>x.EffectiveFrom).ThenBy(x=>x.MinWeightKg).ThenBy(x=>x.Id).ToArrayAsync(ct)).Select(PricingReadQueries.Data).ToArray();var day=date??InventoryRules.Today(time);
        return new(SqlInventoryService.Data(type),rows,PricingRules.Coverage(type.MinWeightKg,type.MaxWeightKg,rows,day),day);
    }
    public async Task<IReadOnlyList<SurchargeRow>> Surcharges(InventoryActor actor,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();if(actor.Role!="ADMIN"||!await writes.Authorized(db,actor,false,ct))throw new UnauthorizedAccessException();var version=await writes.Version(db,Guid.Empty,false,ct);
        return(await db.SurchargeRules.AsNoTracking().OrderBy(x=>x.Code).ToArrayAsync(ct)).Select(x=>new SurchargeRow(x.Id,PricingReadQueries.Input(x),x.IsActive,version)).ToArray();
    }
    public async Task<IReadOnlyList<SurchargeRow>> Schedule(DateOnly referenceDate,CancellationToken ct=default)
    {
        await using var scope=scopes.CreateAsyncScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return(await db.SurchargeRules.AsNoTracking().Where(x=>x.IsActive&&x.IsPubliclyListed&&(x.AppliesToDate==null||x.AppliesToDate>=referenceDate)).OrderBy(x=>x.RuleCategory).ThenBy(x=>x.AppliesFromDate).ThenBy(x=>x.Id).ToArrayAsync(ct)).Select(x=>new SurchargeRow(x.Id,PricingReadQueries.Input(x),true,"")).ToArray();
    }
    private RoomPricingTier New(RateRow r,Guid actor)=>new(){RoomTypeId=r.TypeId,TierName=r.Name,MinWeightKg=r.Min,MaxWeightKg=r.Max,PricePerNightVnd=r.Base,AdditionalPetPricePerNightVnd=r.Shared,PricePerHourVnd=r.Hourly,EffectiveFrom=r.From,EffectiveTo=r.To,IsActive=true,CreatedByUserId=actor,CreatedAtUtc=time.GetUtcNow().UtcDateTime};
    private static RateInput Normalize(RateInput row)=>row with{Name=InventoryRules.Text(row.Name),Reason=InventoryRules.Optional(row.Reason)};
    public Task<InventoryResult> Add(InventoryActor actor,Guid typeId,RateInput row,DateOnly from,DateOnly? to,string intent,CancellationToken ct=default)
    {
        row=Normalize(row);
        return writes.Write(actor,"PRICE_RATE_CREATED",typeId,intent,new{row,from,to},"RoomPricingTier",row.Reason,async(db,c)=>
    {
        var type=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==typeId&&x.IsActive,c);if(type is null)return new(404);
        if(!PricingRules.ValidRate(row,type.MinWeightKg,type.MaxWeightKg)||to<from)return Invalid();
        var data=new RateRow(Guid.Empty,typeId,row.Name,row.Min,row.Max,row.Base,row.Shared,from,to,true) { Hourly = row.Hourly };
        var existing=await db.RoomPricingTiers.Where(x=>x.RoomTypeId==typeId&&x.IsActive).ToArrayAsync(c);
        if(existing.Any(x=>PricingRules.RatesOverlap(PricingReadQueries.Data(x),data)))return new(409,"Khoảng cân nặng và ngày của biểu giá bị chồng lấn.");
        var entity=New(data,actor.Id);db.RoomPricingTiers.Add(entity);writes.Touch(db,type);return new(303,Id:entity.Id);
    },ct);
    }
    public Task<InventoryResult> Replace(InventoryActor actor,Guid typeId,IReadOnlyList<RateInput> rows,DateOnly from,DateOnly? to,string reason,string intent,CancellationToken ct=default)
    {
        rows=rows.Select(Normalize).ToArray();reason=InventoryRules.Text(reason);
        if(!Reason(reason))return Task.FromResult(Invalid("Lý do thay biểu giá từ 10–500 ký tự."));
        return writes.Write(actor,"PRICE_SET_REPLACED",typeId,intent,new{rows,from,to,reason},"RoomType",reason,async(db,c)=>
        {
            var type=await db.RoomTypes.SingleOrDefaultAsync(x=>x.Id==typeId&&x.IsActive,c);if(type is null)return new(404);
            var old=await db.RoomPricingTiers.Where(x=>x.RoomTypeId==typeId&&x.IsActive).ToArrayAsync(c);RateReplacement plan;
            try{plan=PricingRules.BuildReplacement(old.Select(PricingReadQueries.Data).ToArray(),typeId,rows,from,to,InventoryRules.Today(time),type.MinWeightKg,type.MaxWeightKg);}catch(ArgumentException){return Invalid("Khoảng thay thế hoặc các bậc giá chưa hợp lệ.");}
            foreach(var r in old.Where(x=>plan.Retire.Contains(x.Id)))r.IsActive=false;
            await db.SaveChangesAsync(c);await writes.Point("AfterRateRetirement",c);
            db.RoomPricingTiers.AddRange(plan.Insert.Select(r=>New(r,actor.Id)));writes.Touch(db,type);return new(303,Id:typeId);
        },ct);
    }
    public Task<InventoryResult> Retire(InventoryActor actor,Guid typeId,Guid tierId,string reason,string intent,CancellationToken ct=default)
    {
        if(!Reason(reason))return Task.FromResult(Invalid("Lý do ngừng giá từ 10–500 ký tự."));
        return writes.Write(actor,"PRICE_RATE_RETIRED",typeId,intent,new{tierId,reason},"RoomPricingTier",reason,async(db,c)=>
        {
            var row=await db.RoomPricingTiers.SingleOrDefaultAsync(x=>x.Id==tierId&&x.RoomTypeId==typeId,c);if(row is null)return new(404);if(!row.IsActive)return new(303,Id:row.Id);row.IsActive=false;writes.Touch(db,await db.RoomTypes.SingleAsync(x=>x.Id==typeId,c));return new(303,"Đã ngừng giá; hãy kiểm tra khoảng giá còn thiếu.",row.Id);
        },ct);
    }
    private SurchargeRule NewSurcharge(SurchargeInput v)=>new(){Code=v.Code,Name=v.Name,RuleCategory=v.Category,CalculationMethod=v.Method,FlatAmountVnd=v.Flat,RatePercent=v.Percent,AppliesFromDate=v.From,AppliesToDate=v.To,TriggerTimeStart=v.Start,TriggerTimeEnd=v.End,Description=v.Description,IsPubliclyListed=v.Listed,IsActive=true,CreatedAtUtc=time.GetUtcNow().UtcDateTime,UpdatedAtUtc=time.GetUtcNow().UtcDateTime};
    public Task<InventoryResult> Surcharge(InventoryActor actor,Guid? id,SurchargeInput input,string action,string reason,string intent,CancellationToken ct=default)
    {
        input=input with{Code=InventoryRules.Text(input.Code).ToUpperInvariant(),Name=InventoryRules.Text(input.Name),Category=InventoryRules.Text(input.Category),Method=InventoryRules.Text(input.Method),Description=InventoryRules.Optional(input.Description)};reason=InventoryRules.Text(reason);
        if(action is not("Create" or "Replace" or "Retire"))return Task.FromResult(new InventoryResult(400));
        if(action!="Retire"&&!PricingRules.ValidSurcharge(input)||action!="Create"&&!Reason(reason))return Task.FromResult(Invalid("Phụ thu, khoảng thời gian hoặc lý do chưa hợp lệ."));
        return writes.Write(actor,"PRICE_SURCHARGE_"+(action=="Create"?"CREATED":action=="Replace"?"REPLACED":"RETIRED"),id??Guid.Empty,intent,new{input,action,reason},"SurchargeRule",string.IsNullOrWhiteSpace(reason)?null:reason,async(db,c)=>
        {
            var old=id is {} key?await db.SurchargeRules.SingleOrDefaultAsync(x=>x.Id==key,c):null;if(action!="Create"&&old is null)return new(404);
            if(action=="Retire"){if(!old!.IsActive)return new(303,Id:old.Id);old.IsActive=false;old.UpdatedAtUtc=time.GetUtcNow().UtcDateTime;return new(303,Id:old.Id);}
            if(old is not null&&(!old.IsActive||old.RuleCategory!=input.Category||input.Code==old.Code||input.From is null||input.From<InventoryRules.Today(time)))return Invalid("Thay thế cần mã mới, cùng loại và ngày bắt đầu không ở quá khứ.");
            var inserts=new List<SurchargeInput>{input};
            if(old is not null)
            {
                var previous=PricingReadQueries.Input(old);if(!PricingRules.DateOverlap(previous.From,previous.To,input.From,input.To))return Invalid("Khoảng thay thế phải giao lịch cũ.");
                if(previous.From is null||previous.From<input.From)inserts.Add(previous with{Code="SCB-"+Guid.NewGuid().ToString("N"),To=input.From!.Value.AddDays(-1)});
                if(input.To is {} end&&end<DateOnly.MaxValue&&(previous.To is null||previous.To>end))inserts.Add(previous with{Code="SCB-"+Guid.NewGuid().ToString("N"),From=end.AddDays(1)});
            }
            var active=(await db.SurchargeRules.Where(x=>x.IsActive&&x.Id!=(id??Guid.Empty)).ToArrayAsync(c)).Select(PricingReadQueries.Input).Concat(inserts).ToArray();
            for(var a=0;a<active.Length;a++)for(var b=a+1;b<active.Length;b++)if(PricingRules.SurchargeOverlap(active[a],active[b]))return new(409,"Phụ thu cùng loại đang chồng lấn ngày và giờ.");
            if(old is not null){old.IsActive=false;old.UpdatedAtUtc=time.GetUtcNow().UtcDateTime;await db.SaveChangesAsync(c);await writes.Point("AfterSurchargeRetirement",c);}
            var entities=inserts.Select(NewSurcharge).ToArray();db.SurchargeRules.AddRange(entities);return new(303,Id:entities[0].Id);
        },ct);
    }
}
