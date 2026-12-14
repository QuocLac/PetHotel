using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Inventory;
namespace PetHotel.Tests.Integration.Inventory;

public sealed class G01DevelopmentFactAttribute:FactAttribute
{public G01DevelopmentFactAttribute(){if(Environment.GetEnvironmentVariable("G01_DEV_SQL_GO")!="GO-G01-DEEP-01")Skip="Requires explicit G01 Development SQL GO and verified target; no mock SQL evidence.";}}
[CollectionDefinition("G01 Development SQL",DisableParallelization=true)]public sealed class InventoryDevelopmentCollection;
internal sealed class G01Clock:TimeProvider
{public DateTimeOffset Now{get;set;}=DateTimeOffset.UtcNow;public override DateTimeOffset GetUtcNow()=>Now;}
internal sealed class G01Observer:IInventoryCommitObserver
{public string? FailAt{get;set;}public Func<string,CancellationToken,Task>? Callback{get;set;}public async Task Observe(string point,CancellationToken ct){if(Callback is not null)await Callback(point,ct);if(FailAt==point)throw new IOException("G01 controlled test fault");}}
internal sealed class InventoryDevelopmentFixture:IAsyncDisposable
{
    public const string Revision2Go="GO-G01-DATA-01-R2";
    public const string Revision2Governance="2ae0a26462cb6fb00302906d683b26a9bc13388d";
    public bool Revision2{get;private set;}
    private bool Initialized;
    private R2BudgetGuard? BudgetGuard;
    private readonly Dictionary<Guid,Guid> R2Memberships=[];
    public string RunTag{get;private set;}="G01-"+Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    public string Runtime{get;private set;}=null!;private string Setup=null!;
    public string Evidence{get;private set;}=null!;public string MediaRoot=>Path.Combine(Evidence,"private",RunTag,"room-media");
    public ServiceProvider Provider{get;private set;}=null!;
    public G01Clock Clock{get;}=new();public G01Observer Observer{get;}=new();
    public Func<AppDbContext,PetHotel.Infrastructure.Persistence.Locking.IApplicationLockManager>? LockFactory{get;set;}
    public InventoryActor Admin{get;private set;}=null!;public InventoryActor Staff{get;private set;}=null!;public InventoryActor Customer{get;private set;}=null!;
    public Dictionary<string,string> Emails{get;}=[];public string Password{get;private set;}=Convert.ToHexString(RandomNumberGenerator.GetBytes(20))+"g!";
    public bool ResumedSmoke{get;private set;}
    public Guid ResumedTypeId{get;private set;}
    public Guid ResumedRoomId{get;private set;}
    public List<Guid> OwnedTypes{get;}=[];public List<Guid> OwnedRooms{get;}=[];public List<Guid> OwnedUsers{get;}=[];
    private readonly List<Guid> OwnedBookings=[],OwnedPets=[];
    public Guid CustomerProfileId{get;private set;}
    private string? BeforeTypes,BeforeRooms;private readonly HashSet<Guid> ForeignTypes=[],ForeignRooms=[];
    private Guid[] PriorBookingIds=[],PriorItemIds=[],PriorStayIds=[],PriorChargeIds=[];
    private string? PriorBookingDigest,PriorItemDigest,PriorStayDigest,PriorChargeDigest;
    public IInventoryAdminService Inventory=>Provider.GetRequiredService<IInventoryAdminService>();public IPricingAdminService Pricing=>Provider.GetRequiredService<IPricingAdminService>();public ICatalogMediaService Media=>Provider.GetRequiredService<ICatalogMediaService>();public IPublicRoomCatalogReader Catalog=>Provider.GetRequiredService<IPublicRoomCatalogReader>();
    public static AppDbContext Context(string connection)=>new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection,s=>s.CommandTimeout(15)).Options);
    private AppDbContext InstanceContext(string connection)=>Revision2?new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection,s=>s.CommandTimeout(15)).AddInterceptors(BudgetGuard??=new(this)).Options):Context(connection);
    public AppDbContext Fresh()=>InstanceContext(Runtime);public AppDbContext Trusted()=>InstanceContext(Setup);
    public void ConfigureR2Services(IServiceCollection services)
    {if(Revision2)services.AddDbContext<AppDbContext>(o=>o.UseSqlServer(Runtime,s=>s.CommandTimeout(15)).AddInterceptors(BudgetGuard??=new(this)));}
    private static string Hash(object value)=>InventoryWriteScope.Digest(value);
    public async Task Initialize()
    {
        var go=Environment.GetEnvironmentVariable("G01_DEV_SQL_GO");Revision2=go==Revision2Go;
        if(go!="GO-G01-DEEP-01"&&!Revision2)throw new InvalidOperationException("G01 SQL GO required.");
        if(Revision2&&Environment.GetEnvironmentVariable("G01_DEV_SQL_GOVERNANCE")!=Revision2Governance)throw new InvalidOperationException("The recorded revision-2 Governance approval is required.");
        if(Revision2&&Initialized)throw new InvalidOperationException("One bounded fixture instance cannot be initialized twice.");Initialized=true;
        if(Revision2)RunTag="G01R2-"+Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        Runtime=Environment.GetEnvironmentVariable("G01_DEV_SQL")??throw new InvalidOperationException("Runtime missing.");Setup=Environment.GetEnvironmentVariable("G01_DEV_SQL_SETUP")??throw new InvalidOperationException("Setup missing.");
        foreach(var value in new[]{Runtime,Setup}){var b=new SqlConnectionStringBuilder(value);if(b.DataSource!="."||b.InitialCatalog!="PetHotel")throw new InvalidOperationException("Only exact local Development target authorized.");}
        if(new SqlConnectionStringBuilder(Runtime).UserID!="pethotel_app")throw new InvalidOperationException("Runtime must use existing pethotel_app.");
        if(Revision2&&!new SqlConnectionStringBuilder(Setup).IntegratedSecurity)throw new InvalidOperationException("Revision-2 identity setup requires the existing Windows setup identity.");
        Evidence=Path.GetFullPath(Environment.GetEnvironmentVariable("G01_EVIDENCE")??throw new InvalidOperationException("External evidence required."));var evidenceRoot=Revision2?@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\":@"D:\PetHotel\Dev\G01-20261109\";if(!Evidence.StartsWith(evidenceRoot,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Task-owned evidence required.");Directory.CreateDirectory(Evidence);
        await using var seed=Trusted();await seed.Database.OpenConnectionAsync();var connection=(SqlConnection)seed.Database.GetDbConnection();
        using(var q=connection.CreateCommand()){q.CommandText="SELECT COUNT(*) FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7' AND CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))=N'LAPTOP-OP60JBSA'";Assert.Equal(1,Convert.ToInt32(await q.ExecuteScalarAsync()));}
        Assert.Equal(new[]{"20261027115638_InitialBootstrap","20261031050445_GlobalSchemaBaselineV1_1","20261105143630_AddUserAvatar","20261107135354_AddPetPhotoAlbum"},await seed.Database.GetAppliedMigrationsAsync());Assert.False(seed.Database.HasPendingModelChanges());
        // Historical provisioning belongs exclusively to the old GO. Revision 2 never enters this branch.
        if(!Revision2)using(var q=connection.CreateCommand())
        {
            q.CommandText="IF DATABASE_PRINCIPAL_ID(N'pethotel_app') IS NULL THROW 51000,'Existing runtime principal required',1;";await q.ExecuteNonQueryAsync();
            var rights=new Dictionary<string,string[]>{{"RoomType",["SELECT","INSERT","UPDATE"]},{"Room",["SELECT","INSERT","UPDATE"]},{"RoomMaintenanceBlock",["SELECT","INSERT","UPDATE"]},{"RoomPricingTier",["SELECT","INSERT","UPDATE"]},{"Amenity",["SELECT","INSERT","UPDATE"]},{"RoomTypeMedia",["SELECT","INSERT","UPDATE"]},{"SurchargeRule",["SELECT","INSERT","UPDATE"]},{"RoomTypeAmenity",["SELECT","INSERT","DELETE"]},{"RoomAllocation",["SELECT"]},{"RoomAllocationNight",["SELECT"]},{"RoomNightOwnership",["SELECT"]},{"HotelProfileSetting",["SELECT"]}};
            foreach(var item in rights)foreach(var right in item.Value)
            {q.CommandText=$"DECLARE @ok int; EXECUTE AS USER=N'pethotel_app'; SET @ok=HAS_PERMS_BY_NAME(N'dbo.{item.Key}',N'OBJECT',N'{right}'); REVERT; IF @ok=0 GRANT {right} ON OBJECT::dbo.[{item.Key}] TO [pethotel_app]; SELECT CASE WHEN @ok=0 THEN N'GRANTED_MISSING' ELSE N'PRESENT' END;";var outcome=await q.ExecuteScalarAsync();await Receipt("PERMISSION",new{Object="dbo."+item.Key,Permission=right,Outcome=outcome});}
        }
        await using(var runtime=Fresh())
        {
            await runtime.Database.OpenConnectionAsync();using var q=((SqlConnection)runtime.Database.GetDbConnection()).CreateCommand();q.CommandText="SELECT CASE WHEN ORIGINAL_LOGIN()=N'pethotel_app' AND USER_NAME()=N'pethotel_app' AND IS_SRVROLEMEMBER('sysadmin')=0 AND IS_ROLEMEMBER('db_owner')=0 AND HAS_PERMS_BY_NAME(N'dbo.Room',N'OBJECT',N'DELETE')=0 AND HAS_PERMS_BY_NAME(N'dbo.RoomType',N'OBJECT',N'DELETE')=0 AND HAS_PERMS_BY_NAME(DB_NAME(),N'DATABASE',N'ALTER')=0 THEN 1 ELSE 0 END";Assert.Equal(1,Convert.ToInt32(await q.ExecuteScalarAsync()));
            if(Revision2)
            {
                var rights=new Dictionary<string,string[]>{{"RoomType",["SELECT","INSERT","UPDATE"]},{"Room",["SELECT","INSERT","UPDATE"]},{"RoomMaintenanceBlock",["SELECT","INSERT","UPDATE"]},{"RoomPricingTier",["SELECT","INSERT","UPDATE"]},{"Amenity",["SELECT","INSERT","UPDATE"]},{"RoomTypeMedia",["SELECT","INSERT","UPDATE"]},{"SurchargeRule",["SELECT","INSERT","UPDATE"]},{"MediaAsset",["SELECT","INSERT","UPDATE"]},{"RoomTypeAmenity",["SELECT","INSERT","DELETE"]},{"RoomAllocation",["SELECT"]},{"RoomAllocationNight",["SELECT"]},{"RoomNightOwnership",["SELECT"]},{"HotelProfileSetting",["SELECT"]},{"AspNetUsers",["SELECT","UPDATE"]},{"AspNetRoles",["SELECT"]},{"AspNetUserRoles",["SELECT"]},{"StaffProfile",["SELECT"]},{"CustomerProfile",["SELECT"]},{"AuditLog",["SELECT","INSERT"]},{"Booking",["SELECT"]},{"BookingPetItem",["SELECT"]},{"StayRecord",["SELECT"]},{"Pet",["SELECT"]},{"PetPhoto",["SELECT"]}};
                foreach(var item in rights)foreach(var right in item.Value)
                {q.CommandText="SELECT HAS_PERMS_BY_NAME(@object,N'OBJECT',@permission)";q.Parameters.Clear();q.Parameters.AddWithValue("@object","dbo."+item.Key);q.Parameters.AddWithValue("@permission",right);if(Convert.ToInt32(await q.ExecuteScalarAsync())!=1)throw new InvalidOperationException("Revision-2 runtime permission missing: dbo."+item.Key+" "+right);await Receipt("PERMISSION",new{Object="dbo."+item.Key,Permission=right,Outcome="VERIFIED_PRESENT_NO_PROVISIONING"});}
            }
        }
        var resumePath=Environment.GetEnvironmentVariable("G01_R2_SMOKE_RESUME");
        if(!string.IsNullOrWhiteSpace(resumePath))await ResumeOwnedSmoke(seed,resumePath);
        var oldTypes=await seed.RoomTypes.AsNoTracking().Where(x=>!OwnedTypes.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync();var oldRooms=await seed.Rooms.AsNoTracking().Where(x=>!OwnedRooms.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync();BeforeTypes=Hash(oldTypes);BeforeRooms=Hash(oldRooms);ForeignTypes.UnionWith(oldTypes.Select(x=>x.Id));ForeignRooms.UnionWith(oldRooms.Select(x=>x.Id));
        var priorBookings=await seed.Bookings.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync();PriorBookingIds=priorBookings.Select(x=>x.Id).ToArray();PriorBookingDigest=Hash(priorBookings);
        var priorItems=await seed.BookingPetItems.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync();PriorItemIds=priorItems.Select(x=>x.Id).ToArray();PriorItemDigest=Hash(priorItems);
        var priorStays=await seed.StayRecords.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync();PriorStayIds=priorStays.Select(x=>x.Id).ToArray();PriorStayDigest=Hash(priorStays);
        var priorCharges=await seed.BookingChargeLines.AsNoTracking().OrderBy(x=>x.Id).ToArrayAsync();PriorChargeIds=priorCharges.Select(x=>x.Id).ToArray();PriorChargeDigest=Hash(priorCharges);
        if(!ResumedSmoke)await using(var tx=await seed.Database.BeginTransactionAsync())
        {
            if(Revision2)await R2Locks(seed,false);
            foreach(var role in new[]{"ADMIN","STAFF","CUSTOMER"})
            {
                var email=RunTag+"."+role.ToLowerInvariant()+"@example.invalid";Emails[role]=email;
                var u=new ApplicationUser{Id=Guid.NewGuid(),UserName=email,NormalizedUserName=email.ToUpperInvariant(),Email=email,NormalizedEmail=email.ToUpperInvariant(),EmailConfirmed=true,FullName=role=="ADMIN"?"Quản trị viên MyPet":role=="STAFF"?"Nhân viên MyPet":"Khách hàng MyPet",AccountStatus="ACTIVE",SecurityStamp=Guid.NewGuid().ToString("N"),ConcurrencyStamp=Guid.NewGuid().ToString("N"),CreatedAtUtc=Clock.Now.UtcDateTime,UpdatedAtUtc=Clock.Now.UtcDateTime,LockoutEnabled=true};u.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(u,Password);seed.Users.Add(u);OwnedUsers.Add(u.Id);
                var roleId=await seed.Roles.Where(r=>r.NormalizedName==role).Select(r=>r.Id).SingleAsync();if(Revision2)R2Memberships.Add(u.Id,roleId);seed.UserRoles.Add(new(){UserId=u.Id,RoleId=roleId});var actor=new InventoryActor(u.Id,u.SecurityStamp!,role,new string('A',64),"G01TEST");if(role=="ADMIN")Admin=actor;else if(role=="STAFF")Staff=actor;else Customer=actor;
            }
            seed.StaffProfiles.Add(new(){UserId=Staff.Id,StaffCode=RunTag,IsActiveDuty=true,CreatedByUserId=Admin.Id,CreatedAtUtc=Clock.Now.UtcDateTime,UpdatedAtUtc=Clock.Now.UtcDateTime});
            var profile=new CustomerProfile{UserId=Customer.Id,CreatedAtUtc=Clock.Now.UtcDateTime,UpdatedAtUtc=Clock.Now.UtcDateTime};seed.CustomerProfiles.Add(profile);CustomerProfileId=profile.Id;
            if(Revision2)seed.AuditLogs.Add(new(){OccurredAtUtc=Clock.Now.UtcDateTime,ActorType="SYSTEM",ActionCode="G01_R2_FIXTURE_INITIALIZED",EntityType="DevelopmentFixture",EntityId=RunTag,Summary="Khởi tạo dữ liệu kiểm thử quản trị theo phạm vi đã duyệt.",Reason="Scoped trusted setup of three temporary identities; no canonical account changes.",CorrelationId=RunTag+"-INIT"});
            await seed.SaveChangesAsync();await tx.CommitAsync();
        }
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:PetHotelDb",Runtime},{"Uploads:RoomCatalogRoot",MediaRoot},{"Uploads:PetMediaRoot",Path.Combine(Evidence,"private",RunTag,"pet-media")}}).Build();
        var services=new ServiceCollection();services.AddLogging();services.AddSingleton<TimeProvider>(Clock);services.AddInfrastructure(config);services.Replace(ServiceDescriptor.Singleton<IInventoryCommitObserver>(Observer));
        ConfigureR2Services(services);
        if(LockFactory is not null)services.Replace(ServiceDescriptor.Scoped<PetHotel.Infrastructure.Persistence.Locking.IApplicationLockManager>(sp=>LockFactory(sp.GetRequiredService<AppDbContext>())));
        services.AddSingleton<Microsoft.Extensions.Hosting.IHostEnvironment>(new G01Environment());Provider=services.BuildServiceProvider();
        if(Revision2)await Receipt("START",new{Target="./PetHotel",Guid="53a98005-ef14-4f87-b41d-4aab688ae9d7",Runtime="pethotel_app",ForeignTypeCount=ForeignTypes.Count,ForeignRoomCount=ForeignRooms.Count,OwnedUsers,Revision2,Go=go});
        else await Receipt("START",new{Target="./PetHotel",Guid="53a98005-ef14-4f87-b41d-4aab688ae9d7",Runtime="pethotel_app",ForeignTypeCount=ForeignTypes.Count,ForeignRoomCount=ForeignRooms.Count,OwnedUsers});
    }

    // Continue the SAME bounded smoke after a host-only failure. Never allocate a second identity cohort.
    private async Task ResumeOwnedSmoke(AppDbContext setup,string path)
    {
        if(!Revision2||!Path.GetFullPath(path).StartsWith(@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\browser-smoke\private\",StringComparison.OrdinalIgnoreCase))throw new IOException("Only this task's private smoke session may be resumed.");
        using var session=JsonDocument.Parse(await File.ReadAllTextAsync(path));var s=session.RootElement;var tag=s.GetProperty("RunTag").GetString()!;
        if(!System.Text.RegularExpressions.Regex.IsMatch(tag,"^G01R2-[A-F0-9]{12}$")||s.GetProperty("Go").GetString()!=Revision2Go)throw new IOException("Invalid smoke resume identity.");
        var receipt=File.ReadLines(Path.Combine(Evidence,"fixture-ledger.jsonl")).Select(line=>JsonSerializer.Deserialize<JsonElement>(line)).LastOrDefault(x=>x.GetProperty("RunTag").GetString()==tag&&x.GetProperty("stage").GetString()=="RETIRED");
        if(receipt.ValueKind!=JsonValueKind.Object||!receipt.GetProperty("data").GetProperty("ForeignDataUnchanged").GetBoolean())throw new IOException("A verified retirement of this exact fixture is required before resume.");
        var manifest=receipt.GetProperty("data").GetProperty("PersistedOwnedManifest");BudgetGuard!.Restore(manifest);RunTag=tag;Password=s.GetProperty("Password").GetString()!;
        OwnedUsers.AddRange(BudgetGuard.Ids("User"));OwnedTypes.AddRange(BudgetGuard.Ids("Type"));OwnedRooms.AddRange(BudgetGuard.Ids("Room"));
        ResumedTypeId=s.GetProperty("TypeId").GetGuid();ResumedRoomId=s.GetProperty("RoomId").GetGuid();
        if(OwnedUsers.Count!=3||OwnedTypes.Count is <1 or >2||OwnedRooms.Count is <1 or >6||!OwnedTypes.Contains(ResumedTypeId)||!OwnedRooms.Contains(ResumedRoomId)||!await setup.Rooms.AsNoTracking().AnyAsync(x=>x.Id==ResumedRoomId&&x.RoomTypeId==ResumedTypeId,default))throw new IOException("Only the same bounded smoke identities and recorded showcase may be continued.");
        if(!await setup.AuditLogs.AnyAsync(x=>x.ActionCode=="G01_R2_FIXTURE_INITIALIZED"&&x.EntityId==tag)||!await setup.AuditLogs.AnyAsync(x=>x.ActionCode=="G01_R2_IDENTITIES_RETIRED"&&x.EntityId==tag))throw new IOException("Smoke initialization/retirement provenance is missing.");
        foreach(var type in await setup.RoomTypes.AsNoTracking().Where(x=>OwnedTypes.Contains(x.Id)).ToArrayAsync())if(!type.Code.StartsWith(tag+"-",StringComparison.Ordinal)||type.IsActive)throw new IOException("Unexpected smoke type state.");
        await using var tx=await setup.Database.BeginTransactionAsync();await R2Locks(setup,false);
        foreach(var role in new[]{"ADMIN","STAFF","CUSTOMER"})
        {
            var email=tag+"."+role.ToLowerInvariant()+"@example.invalid";var user=await setup.Users.SingleAsync(x=>x.Email==email&&OwnedUsers.Contains(x.Id));
            if(user.AccountStatus!="DEACTIVATED"||new PasswordHasher<ApplicationUser>().VerifyHashedPassword(user,user.PasswordHash!,Password)==PasswordVerificationResult.Failed)throw new IOException("Fixture credential or lifecycle mismatch; no reset is permitted.");
            var roleId=await setup.Roles.Where(x=>x.NormalizedName==role).Select(x=>x.Id).SingleAsync();if(await setup.UserRoles.CountAsync(x=>x.UserId==user.Id)!=1||!await setup.UserRoles.AnyAsync(x=>x.UserId==user.Id&&x.RoleId==roleId))throw new IOException("Fixture role membership changed.");
            R2Memberships.Add(user.Id,roleId);Emails[role]=email;user.AccountStatus="ACTIVE";user.DeactivatedAtUtc=null;user.SecurityStamp=Guid.NewGuid().ToString("N");
            var actor=new InventoryActor(user.Id,user.SecurityStamp,role,new string('A',64),"G01TEST");if(role=="ADMIN")Admin=actor;else if(role=="STAFF")Staff=actor;else Customer=actor;
        }
        var staff=await setup.StaffProfiles.SingleAsync(x=>x.UserId==Staff.Id&&x.StaffCode==tag&&x.CreatedByUserId==Admin.Id);staff.IsActiveDuty=true;
        CustomerProfileId=await setup.CustomerProfiles.Where(x=>x.UserId==Customer.Id).Select(x=>x.Id).SingleAsync();
        setup.AuditLogs.Add(new(){OccurredAtUtc=DateTime.UtcNow,ActorUserId=Admin.Id,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode="G01_R2_SMOKE_RESUMED",EntityType="DevelopmentFixture",EntityId=tag,Summary="Tiếp tục đúng bộ dữ liệu kiểm thử sau khi sửa cấu hình test host.",Reason="Reuse existing three temporary identities; zero new fixture identities, no credential reset."});
        await setup.SaveChangesAsync();await tx.CommitAsync();ResumedSmoke=true;
    }
    public Task Receipt(string stage,object data)=>File.AppendAllTextAsync(Path.Combine(Evidence,"fixture-ledger.jsonl"),JsonSerializer.Serialize(new{RunTag,stage,data})+Environment.NewLine);
    public async Task<string> Intent(string action,Guid root)=> (await Inventory.Form(Admin,action,root)).Intent;
    public void TrackPet(Guid id){if(Revision2)throw new InvalidOperationException("Revision-2 smoke fixture cannot add pets or future-module obligations.");OwnedPets.Add(id);}
    public TypeInput TypeInput(string suffix="TYPE",string species="DOG",int slots=3)=>new(RunTag+"-"+suffix,species=="CAT"?"Góc nghỉ Mèo Mây":"Phòng nghỉ Nắng Mai",(RunTag+"-"+suffix).ToLowerInvariant(),"Không gian minh họa, chưa phải phòng đang kinh doanh.","Một chốn nghỉ nhẹ nhàng để bạn tìm hiểu không gian và tiện nghi dành cho bé. Hình ảnh và thông tin này dùng để minh họa.",species,0,20,null,null,2,200,100,180,slots,null,0);
    public async Task<TypeData> NewType(string suffix="TYPE",string species="DOG",int slots=3)
    {var result=await Inventory.SaveType(Admin,null,TypeInput(suffix,species,slots),await Intent("INV_TYPE_CREATED",Guid.Empty));Assert.Equal(303,result.Status);if(!OwnedTypes.Contains(result.Id!.Value))OwnedTypes.Add(result.Id.Value);var data=await Inventory.Type(Admin,result.Id.Value);await Receipt("TYPE",new{data!.Id});return data!;}
    public async Task<RoomData> NewRoom(TypeData type,string suffix="ROOM",int cap=3)
    {var result=await Inventory.SaveRoom(Admin,null,new(type.Id,RunTag+"-"+suffix,RunTag+"-"+type.Value.TargetSpecies,cap),await Intent("INV_ROOM_CREATED",type.Id));Assert.Equal(303,result.Status);if(!OwnedRooms.Contains(result.Id!.Value))OwnedRooms.Add(result.Id.Value);return (await Inventory.Room(Admin,result.Id.Value))!;}
    public async Task<(Guid Booking,Guid Item,Guid Allocation)> SeedObligation(RoomData room,DateOnly day,int slot,bool live=false,Guid? tierId=null,bool completed=false)
    {
        if(Revision2)throw new InvalidOperationException("Revision-2 smoke fixture cannot seed Booking, Stay or allocation data.");
        if(!OwnedRooms.Contains(room.Id))throw new InvalidOperationException("Own fixture room required.");
        await using var db=Trusted();await using var tx=await db.Database.BeginTransactionAsync();var now=Clock.Now.UtcDateTime;
        var pet=new Pet{CustomerId=CustomerProfileId,PetCode=RunTag+"-P"+OwnedPets.Count,Name="G01 synthetic pet",NormalizedName="G01 SYNTHETIC PET",Species="DOG",Sex="UNKNOWN",WeightKg=5,IsActive=true,CreatedAtUtc=now,UpdatedAtUtc=now};db.Pets.Add(pet);OwnedPets.Add(pet.Id);
        var booking=new Booking{CustomerId=CustomerProfileId,BookingCode=RunTag+"-B"+OwnedBookings.Count,CheckInDate=day,CheckOutDate=day.AddDays(1),NightsCount=1,BookingStatus=live?"CHECKED_IN":completed?"CHECKED_OUT":"CONFIRMED",SubmittedAtUtc=now,UpdatedAtUtc=now};db.Bookings.Add(booking);OwnedBookings.Add(booking.Id);
        var item=new BookingPetItem{BookingId=booking.Id,CustomerId=CustomerProfileId,PetId=pet.Id,RequestedRoomTypeId=room.TypeId,PetSpeciesSnapshot="DOG",PetWeightKgSnapshot=5,AppliedPricingTierId=tierId,QuotedBaseNightlyRate=400000,QuotedSharedNightlyRate=120000,StayItemStatus=live?"CHECKED_IN":completed?"CHECKED_OUT":"ALLOCATED"};db.BookingPetItems.Add(item);
        var allocation=new RoomAllocation{BookingPetItemId=item.Id,PetId=pet.Id,RoomId=room.Id,SlotNumber=slot,AllocatedFromDate=day,AllocatedToDate=day.AddDays(1),EffectiveToDate=day.AddDays(1),AllocationStatus=completed?"COMPLETED":"ACTIVE",AllocatedByUserId=Staff.Id,AllocatedAtUtc=now};db.RoomAllocations.Add(allocation);
        if(!live)
        {
            if(!await db.RoomNightOwnerships.AnyAsync(x=>x.RoomId==room.Id&&x.StayDate==day))db.RoomNightOwnerships.Add(new(){RoomId=room.Id,StayDate=day,CustomerId=CustomerProfileId,ClaimedAtUtc=now});
            db.RoomAllocationNights.Add(new(){RoomAllocationId=allocation.Id,RoomId=room.Id,SlotNumber=slot,PetId=pet.Id,CustomerId=CustomerProfileId,AllocatedFromDate=day,AllocatedToDate=day.AddDays(1),StayDate=day});
        }
        if(live)db.StayRecords.Add(new(){BookingPetItemId=item.Id,AssignedRoomId=room.Id,StayStatus="CHECKED_IN",CheckedInByUserId=Staff.Id,CheckedInAtUtc=now,CheckInWeightKg=5,VaccineVerificationSummarySnapshot="Synthetic G01",IntakeHealthConditionNote="Synthetic G01",HandedOverByPersonName="Synthetic G01"});
        await db.SaveChangesAsync();await tx.CommitAsync();await Receipt("OBLIGATION",new{booking.Id,Item=item.Id,Allocation=allocation.Id,Pet=pet.Id,Room=room.Id,day,slot,live,completed});return(booking.Id,item.Id,allocation.Id);
    }
    public async ValueTask DisposeAsync()
    {
        if(Setup is null||BeforeTypes is null)return;
        if(Revision2){await DisposeRevision2();return;}
        await using var db=Trusted();await using var tx=await db.Database.BeginTransactionAsync();
        // Only IDs created by this run; never sweep legacy or unrelated data.
        var types=await db.RoomTypes.Where(x=>x.Code.StartsWith(RunTag+"-")).ToArrayAsync();var ids=types.Select(x=>x.Id).ToArray();
        var rooms=await db.Rooms.Where(x=>x.RoomCode.StartsWith(RunTag+"-")).ToArrayAsync();foreach(var r in rooms){r.IsActive=false;r.OperationalStatus="OUT_OF_SERVICE";}foreach(var t in types){t.IsPublished=false;t.IsActive=false;}
        foreach(var r in await db.RoomPricingTiers.Where(x=>ids.Contains(x.RoomTypeId)).ToArrayAsync())r.IsActive=false;
        foreach(var s in await db.SurchargeRules.Where(x=>x.Code.StartsWith(RunTag+"-")||x.Name.StartsWith(RunTag+" ")).ToArrayAsync())s.IsActive=false;
        foreach(var a in await db.Amenities.Where(x=>x.Code.StartsWith(RunTag+"-")).ToArrayAsync())a.IsActive=false;
        foreach(var u in await db.Users.Where(x=>OwnedUsers.Contains(x.Id)).ToArrayAsync()){u.AccountStatus="DEACTIVATED";u.DeactivatedAtUtc=DateTime.UtcNow;u.SecurityStamp=Guid.NewGuid().ToString("N");}
        foreach(var b in await db.Bookings.Where(x=>OwnedBookings.Contains(x.Id)).ToArrayAsync()){b.BookingStatus="CANCELLED";b.CancelledAtUtc=DateTime.UtcNow;b.CancellationReason="Own G01 fixture retired";}
        var items=await db.BookingPetItems.Where(x=>OwnedBookings.Contains(x.BookingId)).ToArrayAsync();foreach(var item in items)item.StayItemStatus="CANCELLED";var itemIds=items.Select(x=>x.Id).ToArray();
        foreach(var a in await db.RoomAllocations.Where(x=>itemIds.Contains(x.BookingPetItemId)).ToArrayAsync())a.AllocationStatus="COMPLETED";
        foreach(var s in await db.StayRecords.Where(x=>itemIds.Contains(x.BookingPetItemId)).ToArrayAsync()){s.StayStatus="CHECKED_OUT";s.CheckedOutAtUtc=DateTime.UtcNow;s.CheckedOutByUserId=Staff.Id;s.SettlementConfirmedAtCheckout=true;}
        foreach(var p in await db.Pets.Where(x=>OwnedPets.Contains(x.Id)).ToArrayAsync())p.IsActive=false;
        await db.SaveChangesAsync();await tx.CommitAsync();
        var foreignTypeRows=await db.RoomTypes.AsNoTracking().Where(x=>ForeignTypes.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync();var foreignRoomRows=await db.Rooms.AsNoTracking().Where(x=>ForeignRooms.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync();
        Assert.Equal(BeforeTypes,Hash(foreignTypeRows));Assert.Equal(BeforeRooms,Hash(foreignRoomRows));
        Assert.Equal(PriorBookingDigest,Hash(await db.Bookings.AsNoTracking().Where(x=>PriorBookingIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorItemDigest,Hash(await db.BookingPetItems.AsNoTracking().Where(x=>PriorItemIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorStayDigest,Hash(await db.StayRecords.AsNoTracking().Where(x=>PriorStayIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorChargeDigest,Hash(await db.BookingChargeLines.AsNoTracking().Where(x=>PriorChargeIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        await Receipt("RETIRED",new{Types=ids,Rooms=rooms.Select(x=>x.Id),Users=OwnedUsers,ForeignDataUnchanged=true,HistoryRetained=true,FilesRetained=true});if(Provider is not null)await Provider.DisposeAsync();
    }
    private async Task DisposeRevision2()
    {
        var budget=BudgetGuard!;var types=budget.Ids("Type");var rooms=budget.Ids("Room");var rates=budget.Ids("Rate");var fees=budget.Ids("Surcharge");var amenities=budget.Ids("Amenity");var photos=budget.Ids("Photo");var assets=budget.Ids("Asset");
        // Charge history is an independent read-only preservation oracle, not a G01 runtime capability.
        await using var historicalRead=Trusted();
        await using(var db=Fresh())
        {
            if(!await db.Users.AnyAsync(x=>OwnedUsers.Contains(x.Id))){if(Provider is not null)await Provider.DisposeAsync();return;}
            await using var tx=await db.Database.BeginTransactionAsync();await R2Locks(db,true);
            foreach(var id in types.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x)))await db.RoomTypes.FromSqlInterpolated($"SELECT * FROM dbo.RoomType WITH (UPDLOCK) WHERE Id={id}").SingleOrDefaultAsync();
            foreach(var id in rooms.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x)))await db.Rooms.FromSqlInterpolated($"SELECT * FROM dbo.Room WITH (UPDLOCK) WHERE Id={id}").SingleOrDefaultAsync();
            if(await db.Rooms.AnyAsync(x=>types.Contains(x.RoomTypeId)&&!rooms.Contains(x.Id))||await db.RoomAllocations.AnyAsync(x=>rooms.Contains(x.RoomId))||await db.StayRecords.AnyAsync(x=>rooms.Contains(x.AssignedRoomId))||await db.BookingPetItems.AnyAsync(x=>types.Contains(x.RequestedRoomTypeId)||x.AppliedPricingTierId!=null&&rates.Contains(x.AppliedPricingTierId.Value))||await historicalRead.BookingChargeLines.AsNoTracking().AnyAsync(x=>x.SourceRuleId!=null&&(rates.Contains(x.SourceRuleId.Value)||fees.Contains(x.SourceRuleId.Value))))throw new InvalidOperationException("Foreign references prevent revision-2 fixture retirement.");
            if(await db.RoomTypeMedias.AnyAsync(x=>(types.Contains(x.RoomTypeId)||assets.Contains(x.MediaAssetId))&&!photos.Contains(x.Id))||await db.Set<PetPhoto>().AnyAsync(x=>assets.Contains(x.MediaAssetId))||await db.Pets.AnyAsync(x=>x.AvatarMediaAssetId!=null&&assets.Contains(x.AvatarMediaAssetId.Value)))throw new InvalidOperationException("Foreign media reference prevents fixture retirement.");
            var links=await db.RoomTypeAmenities.AsNoTracking().Where(x=>types.Contains(x.RoomTypeId)||amenities.Contains(x.AmenityId)).ToArrayAsync();if(links.Any(x=>!budget.OwnsLink(x.RoomTypeId,x.AmenityId)))throw new InvalidOperationException("Foreign amenity reference prevents fixture retirement.");
            foreach(var block in await db.RoomMaintenanceBlocks.Where(x=>rooms.Contains(x.RoomId)).ToArrayAsync())
            {if(!budget.Owns("Block",block.Id))throw new InvalidOperationException("Foreign block prevents fixture retirement.");if(block.Status=="SCHEDULED")block.Status="CANCELLED";else if(block.Status=="IN_PROGRESS"){block.Status="COMPLETED";block.CompletedAtUtc=DateTime.UtcNow;}}
            foreach(var room in await db.Rooms.Where(x=>rooms.Contains(x.Id)).ToArrayAsync()){room.IsActive=false;room.OperationalStatus="OUT_OF_SERVICE";}
            foreach(var type in await db.RoomTypes.Where(x=>types.Contains(x.Id)).ToArrayAsync()){type.IsPublished=false;type.IsActive=false;}
            foreach(var rate in await db.RoomPricingTiers.Where(x=>rates.Contains(x.Id)).ToArrayAsync())rate.IsActive=false;
            foreach(var fee in await db.SurchargeRules.Where(x=>fees.Contains(x.Id)).ToArrayAsync())fee.IsActive=false;
            foreach(var amenity in await db.Amenities.Where(x=>amenities.Contains(x.Id)).ToArrayAsync())amenity.IsActive=false;
            db.AuditLogs.Add(new(){OccurredAtUtc=DateTime.UtcNow,ActorUserId=Admin.Id,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode="G01_R2_FIXTURE_RETIRED",EntityType="DevelopmentFixture",EntityId=RunTag,Summary="Ngừng sử dụng dữ liệu kiểm thử quản trị trong lượt chạy.",Reason="Retire manifest-owned temporary records using runtime; retain history and files."});
            await db.SaveChangesAsync();await tx.CommitAsync();
        }
        // Setup identity is used only for the three owned temporary identities/profiles, never inventory DML.
        await using(var setup=Trusted())
        {
            await using var tx=await setup.Database.BeginTransactionAsync();await R2Locks(setup,false);
            if(!await(from u in setup.Users join ur in setup.UserRoles on u.Id equals ur.UserId join r in setup.Roles on ur.RoleId equals r.Id where !OwnedUsers.Contains(u.Id)&&u.AccountStatus=="ACTIVE"&&r.NormalizedName=="ADMIN"&&setup.UserRoles.Count(link=>link.UserId==u.Id)==1 select u.Id).AnyAsync())throw new InvalidOperationException("The last active Admin invariant prevents fixture identity retirement.");
            foreach(var user in await setup.Users.Where(x=>OwnedUsers.Contains(x.Id)).ToArrayAsync()){user.AccountStatus="DEACTIVATED";user.DeactivatedAtUtc=DateTime.UtcNow;user.SecurityStamp=Guid.NewGuid().ToString("N");}
            foreach(var staff in await setup.StaffProfiles.Where(x=>OwnedUsers.Contains(x.UserId)).ToArrayAsync())staff.IsActiveDuty=false;
            setup.AuditLogs.Add(new(){OccurredAtUtc=DateTime.UtcNow,ActorUserId=Admin.Id,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode="G01_R2_IDENTITIES_RETIRED",EntityType="DevelopmentFixture",EntityId=RunTag,Summary="Ngừng sử dụng ba tài khoản kiểm thử của lượt chạy.",Reason="Owned fixture identity lifecycle only; canonical identities preserved."});
            await setup.SaveChangesAsync();await tx.CommitAsync();
        }
        await using var verify=Fresh();await VerifyForeignData(historicalRead);
        await Receipt("RETIRED",new{Types=types,Rooms=rooms,Users=OwnedUsers,ForeignDataUnchanged=true,HistoryRetained=true,FilesRetained=true,Revision2=true,AttemptedOwnedManifest=budget.Snapshot(),PersistedOwnedManifest=await budget.PersistedSnapshot(verify,CancellationToken.None)});if(Provider is not null)await Provider.DisposeAsync();
    }
    private static async Task R2Locks(AppDbContext db,bool inventory)
    {
        var manager=new PetHotel.Infrastructure.Persistence.Locking.SqlServerApplicationLockManager(db,Microsoft.Extensions.Logging.Abstractions.NullLogger<PetHotel.Infrastructure.Persistence.Locking.SqlServerApplicationLockManager>.Instance);
        var resources=inventory?new[]{PetHotel.Infrastructure.Persistence.Locking.ApplicationLockResource.Inventory,PetHotel.Infrastructure.Persistence.Locking.ApplicationLockResource.AdminInvariant}:new[]{PetHotel.Infrastructure.Persistence.Locking.ApplicationLockResource.AdminInvariant};
        if(!(await manager.AcquireMultipleAsync(resources)).IsAcquired)throw new InvalidOperationException("Fixture retirement lock was not acquired.");
    }
    private async Task VerifyForeignData(AppDbContext db)
    {
        Assert.Equal(BeforeTypes,Hash(await db.RoomTypes.AsNoTracking().Where(x=>ForeignTypes.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(BeforeRooms,Hash(await db.Rooms.AsNoTracking().Where(x=>ForeignRooms.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorBookingDigest,Hash(await db.Bookings.AsNoTracking().Where(x=>PriorBookingIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorItemDigest,Hash(await db.BookingPetItems.AsNoTracking().Where(x=>PriorItemIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorStayDigest,Hash(await db.StayRecords.AsNoTracking().Where(x=>PriorStayIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
        Assert.Equal(PriorChargeDigest,Hash(await db.BookingChargeLines.AsNoTracking().Where(x=>PriorChargeIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync()));
    }
    private sealed class R2BudgetGuard(InventoryDevelopmentFixture fixture):SaveChangesInterceptor
    {
        private readonly object gate=new();
        private readonly Dictionary<string,HashSet<string>> owned=new(StringComparer.Ordinal);
        private static readonly IReadOnlyDictionary<string,int> limits=new Dictionary<string,int>{{"User",3},{"Membership",3},{"CustomerProfile",1},{"StaffProfile",1},{"Type",2},{"Room",6},{"Rate",6},{"Surcharge",2},{"Amenity",4},{"Link",12},{"Block",4},{"Asset",6},{"Photo",6}};
        public void Restore(JsonElement manifest)
        {
            lock(gate)
            {
                if(owned.Count!=0)throw new IOException("Smoke ownership can only be restored once before writes.");
                foreach(var property in manifest.EnumerateObject())
                {
                    var keys=property.Value.EnumerateArray().Select(x=>x.GetString()!).ToHashSet(StringComparer.Ordinal);
                    if(!limits.TryGetValue(property.Name,out var max)||keys.Count>max||keys.Any(k=>k.Split(':').Any(part=>!Guid.TryParseExact(part,"N",out _))))throw new IOException("Invalid persisted smoke ownership envelope.");
                    owned.Add(property.Name,keys);
                }
            }
        }
        public Guid[] Ids(string kind){lock(gate)return owned.GetValueOrDefault(kind,[]).Select(Guid.Parse).ToArray();}
        public bool Owns(string kind,Guid id){lock(gate)return owned.GetValueOrDefault(kind,[]).Contains(id.ToString("N"));}
        public bool OwnsLink(Guid type,Guid amenity)=>Has("Link",type.ToString("N")+":"+amenity.ToString("N"));
        private bool Has(string kind,string id){lock(gate)return owned.GetValueOrDefault(kind,[]).Contains(id);}
        public object Snapshot(){lock(gate)return owned.ToDictionary(x=>x.Key,x=>x.Value.Order().ToArray());}
        public async Task<object> PersistedSnapshot(AppDbContext db,CancellationToken ct)
        {Dictionary<string,string[]> planned;lock(gate)planned=owned.ToDictionary(x=>x.Key,x=>x.Value.ToArray());var result=new Dictionary<string,string[]>();foreach(var pair in planned)result[pair.Key]=await Persisted(db,pair.Key,pair.Value,ct);return result;}
        private static string Kind(object value)=>value switch
        {
            ApplicationUser => "User",IdentityUserRole<Guid> => "Membership",CustomerProfile => "CustomerProfile",StaffProfile => "StaffProfile",
            RoomType => "Type",Room => "Room",RoomPricingTier => "Rate",SurchargeRule => "Surcharge",Amenity => "Amenity",RoomTypeAmenity => "Link",
            RoomMaintenanceBlock => "Block",MediaAsset => "Asset",RoomTypeMedia => "Photo",AuditLog => "Audit",_ => "DENIED"
        };
        private static string Key(Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry entry)
        {
            var properties=entry.Metadata.FindPrimaryKey()?.Properties??throw new IOException("Fixture entity key is required.");
            return string.Join(":",properties.Select(p=>entry.Property(p.Name).CurrentValue is Guid id&&id!=Guid.Empty?id.ToString("N"):throw new IOException("A generated fixture key is required.")));
        }
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData,InterceptionResult<int> result)=>throw new IOException("Revision-2 fixture requires asynchronous guarded persistence.");
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
        {
            if(!fixture.Revision2)return result;var db=(AppDbContext)eventData.Context!;db.ChangeTracker.DetectChanges();var entries=db.ChangeTracker.Entries().Where(x=>x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted).ToArray();
            var setup=new SqlConnectionStringBuilder(db.Database.GetDbConnection().ConnectionString).IntegratedSecurity;
            if(setup&&entries.Any(x=>Kind(x.Entity) is not("User" or "Membership" or "CustomerProfile" or "StaffProfile" or "Audit")))throw new IOException("Windows setup identity cannot perform revision-2 inventory/media DML.");
            if(!setup&&entries.Any(x=>x.State==EntityState.Added&&Kind(x.Entity) is "User" or "Membership" or "CustomerProfile" or "StaffProfile"))throw new IOException("Revision-2 fixture identity initialization must use the scoped setup identity.");
            foreach(var entry in entries)
            {
                var kind=Kind(entry.Entity);if(kind=="Audit"){if(entry.State!=EntityState.Added)throw new IOException("Fixture audit is append-only.");continue;}
                if(!limits.ContainsKey(kind))throw new IOException("This entity is outside the revision-2 smoke envelope.");
                var key=Key(entry);if(entry.State!=EntityState.Added&&!Has(kind,key))throw new IOException("Foreign fixture mutation refused.");
                if(entry.State==EntityState.Deleted&&kind!="Link")throw new IOException("Revision-2 fixture cannot hard-delete business/history records.");
            }
            var added=entries.Where(x=>x.State==EntityState.Added&&Kind(x.Entity)!="Audit").GroupBy(x=>Kind(x.Entity)).ToArray();
            foreach(var group in added)
            {
                var newKeys=group.Select(Key).Where(k=>!Has(group.Key,k)).ToArray();var existing=await Persisted(db,group.Key,newKeys,cancellationToken);
                if(existing.Length!=0)throw new IOException("An existing record cannot be adopted into the smoke manifest.");
            }
            lock(gate)foreach(var group in added)
            {if(!owned.TryGetValue(group.Key,out var keys))owned[group.Key]=keys=[];foreach(var entry in group){keys.Add(Key(entry));if(entry.Entity is RoomType type&&!fixture.OwnedTypes.Contains(type.Id))fixture.OwnedTypes.Add(type.Id);if(entry.Entity is Room room&&!fixture.OwnedRooms.Contains(room.Id))fixture.OwnedRooms.Add(room.Id);}}
            foreach(var entry in entries.Where(x=>Kind(x.Entity)!="Audit"))ValidateOwner(entry.Entity);
            foreach(var group in added)
            {
                string[] keys;lock(gate)keys=owned[group.Key].ToArray();var persisted=await Persisted(db,group.Key,keys,cancellationToken);
                if(persisted.Concat(group.Select(Key)).Distinct(StringComparer.Ordinal).Count()>limits[group.Key])throw new IOException("Revision-2 fixture row budget exceeded: "+group.Key);
            }
            return result;
        }
        private void ValidateOwner(object entity)
        {
            bool Prefix(string value)=>value.StartsWith(fixture.RunTag+"-",StringComparison.Ordinal);
            var valid=entity switch
            {
                ApplicationUser u=>u.Email?.StartsWith(fixture.RunTag+".",StringComparison.OrdinalIgnoreCase)==true&&u.Email.EndsWith("@example.invalid",StringComparison.OrdinalIgnoreCase),
                IdentityUserRole<Guid> link=>fixture.OwnedUsers.Contains(link.UserId)&&fixture.R2Memberships.GetValueOrDefault(link.UserId)==link.RoleId,
                CustomerProfile p=>p.UserId==fixture.Customer.Id,
                StaffProfile p=>p.UserId==fixture.Staff.Id&&p.CreatedByUserId==fixture.Admin.Id,
                RoomType t=>Prefix(t.Code),Room r=>Prefix(r.RoomCode)&&Owns("Type",r.RoomTypeId),
                RoomPricingTier rate=>Owns("Type",rate.RoomTypeId),
                SurchargeRule fee=>Prefix(fee.Code)||fee.Name.StartsWith(fixture.RunTag+" ",StringComparison.Ordinal),
                Amenity amenity=>Prefix(amenity.Code),RoomTypeAmenity link=>Owns("Type",link.RoomTypeId)&&Owns("Amenity",link.AmenityId),
                RoomMaintenanceBlock block=>Owns("Room",block.RoomId)&&block.CreatedByUserId==fixture.Admin.Id,
                MediaAsset asset=>asset.AssetCategory=="ROOM_TYPE_PUBLIC"&&asset.VisibilityScope=="PUBLIC"&&asset.OwnerCustomerId==null&&asset.MediaKind=="IMAGE"&&asset.StorageProvider=="LOCAL_ROOM_CATALOG"&&asset.UploadedByUserId==fixture.Admin.Id,
                RoomTypeMedia photo=>Owns("Type",photo.RoomTypeId)&&Owns("Asset",photo.MediaAssetId),_=>false
            };
            if(!valid)throw new IOException("Fixture namespace, ownership or parent scope is invalid.");
        }
        private async Task<string[]> Persisted(AppDbContext db,string kind,string[] keys,CancellationToken ct)
        {
            if(keys.Length==0)return [];
            if(kind=="Link")
            {var typeIds=Ids("Type");var rows=await db.RoomTypeAmenities.AsNoTracking().Where(x=>typeIds.Contains(x.RoomTypeId)).Select(x=>new{x.RoomTypeId,x.AmenityId}).ToArrayAsync(ct);return rows.Select(x=>x.RoomTypeId.ToString("N")+":"+x.AmenityId.ToString("N")).Where(keys.Contains).ToArray();}
            if(kind=="Membership")
            {var ids=fixture.OwnedUsers.ToArray();var rows=await db.UserRoles.AsNoTracking().Where(x=>ids.Contains(x.UserId)).Select(x=>new{x.UserId,x.RoleId}).ToArrayAsync(ct);return rows.Select(x=>x.UserId.ToString("N")+":"+x.RoleId.ToString("N")).Where(keys.Contains).ToArray();}
            var guids=keys.Select(Guid.Parse).ToArray();return kind switch
            {
                "User"=>await GuidKeys<ApplicationUser>(db,guids,ct),"CustomerProfile"=>await GuidKeys<CustomerProfile>(db,guids,ct),"StaffProfile"=>await GuidKeys<StaffProfile>(db,guids,ct),
                "Type"=>await GuidKeys<RoomType>(db,guids,ct),"Room"=>await GuidKeys<Room>(db,guids,ct),"Rate"=>await GuidKeys<RoomPricingTier>(db,guids,ct),"Surcharge"=>await GuidKeys<SurchargeRule>(db,guids,ct),
                "Amenity"=>await GuidKeys<Amenity>(db,guids,ct),"Block"=>await GuidKeys<RoomMaintenanceBlock>(db,guids,ct),"Asset"=>await GuidKeys<MediaAsset>(db,guids,ct),"Photo"=>await GuidKeys<RoomTypeMedia>(db,guids,ct),_=>throw new IOException("Unknown fixture entity.")
            };
        }
        private static async Task<string[]> GuidKeys<T>(AppDbContext db,Guid[] ids,CancellationToken ct)where T:class
        {var rows=await db.Set<T>().AsNoTracking().Where(x=>ids.Contains(EF.Property<Guid>(x,"Id"))).Select(x=>EF.Property<Guid>(x,"Id")).ToArrayAsync(ct);return rows.Select(x=>x.ToString("N")).ToArray();}
    }
    private sealed class G01Environment:Microsoft.Extensions.Hosting.IHostEnvironment
    {public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="PetHotel.Web";public string ContentRootPath{get;set;}=Path.GetFullPath("src/PetHotel.Web");public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider{get;set;}=new Microsoft.Extensions.FileProviders.NullFileProvider();}
}
