using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using PetHotel.Infrastructure;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Inventory;
using PetHotel.Infrastructure.Persistence.Locking;
using PetHotel.Tests.Integration.Inventory;

namespace PetHotel.Tests.Integration.DevelopmentData;

public enum DemoExecutionMode { DryRun, Apply, Verify, Retire, RefreshCopy }
public sealed record DemoRunOptions(string ManifestPath,string OutputDirectory,string RuntimeConnection,string SetupConnection,string RoomMediaRoot,string PetMediaRoot);
public sealed record DemoRunReport(string Phase,int BusinessRecords,IReadOnlyList<string> Findings);
public sealed class DemoRunState
{
    public string DatasetId { get; set; }="DEMO-H01-V1";
    public string RunId { get; set; }=Guid.NewGuid().ToString("N");
    public string Go { get; set; }=InventoryDevelopmentFixture.Revision2Go;
    public string ManifestSha256 { get; set; }="";
    public DateOnly FrozenDay { get; set; }
    public string Phase { get; set; }="PREPARED";
    public Dictionary<string,Guid> Ids { get; set; }=new(StringComparer.Ordinal);
    public Dictionary<string,DemoCommand> Commands { get; set; }=new(StringComparer.Ordinal);
    public Dictionary<string,string> OriginalRows { get; set; }=new(StringComparer.Ordinal);
    public HashSet<string> AuthorizedSmokeRows { get; set; }=new(StringComparer.Ordinal);
    public string? CopyAmendmentSha256 { get; set; }
    public string FingerprintSalt { get; set; }=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
}
public sealed class DemoCommand
{
    public string Intent { get; set; }="";
    public bool Done { get; set; }
    public Guid? ResultId { get; set; }
}

// An explicitly invoked Development utility, never startup seed or production infrastructure.
public sealed class DevelopmentDemoDataRunner(DemoRunOptions options):IAsyncDisposable
{
    internal const string RepositoryRoot=@"D:\PetHotel\PetHotel";
    public static readonly Guid CanonicalAdmin=Guid.Parse("513e2312-6af2-4468-b2c4-3720bee54b0c");
    public static readonly Guid CanonicalStaff=Guid.Parse("171ca768-7ee7-4c41-b254-210d1b605561");
    public static readonly Guid CanonicalCustomer=Guid.Parse("742901e7-33e5-4f74-86c4-8c2fba97880b");
    public static readonly Guid CanonicalOwner=Guid.Parse("ad6f2ec6-9f78-4b6c-a170-9d327a98bcc4");
    internal DemoRunState State { get; private set; }=new();
    internal ServiceProvider Provider { get; private set; }=null!;
    internal InventoryActor Admin { get; private set; }=null!;
    internal DevelopmentDemoDataManifest Manifest { get; private set; }=null!;
    internal string PrivateDirectory=>Path.Combine(Path.GetFullPath(options.OutputDirectory),"private");
    internal string RawDirectory=>Path.Combine(Path.GetFullPath(options.OutputDirectory),"raw");
    private string StatePath=>Path.Combine(PrivateDirectory,"execution-state.json");
    private readonly DemoPetCodeGenerator petCodes=new();
    internal IInventoryAdminService Inventory=>Provider.GetRequiredService<IInventoryAdminService>();
    private IPricingAdminService Pricing=>Provider.GetRequiredService<IPricingAdminService>();
    private IPetProfileService Pets=>Provider.GetRequiredService<IPetProfileService>();
    private IEmergencyContactService Contacts=>Provider.GetRequiredService<IEmergencyContactService>();
    internal AppDbContext Fresh()=>InventoryDevelopmentFixture.Context(options.RuntimeConnection);
    internal AppDbContext HistoricalRead()=>InventoryDevelopmentFixture.Context(options.SetupConnection);
    internal Guid Id(string table,string key)=>State.Ids[table+":"+key];
    internal string Correlation(string key)=>"DEMOH01-"+State.RunId[..12]+"-"+key;
    internal static string? Text(JsonElement row,string field)=>row.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString():null;
    internal static decimal? Number(JsonElement row,string field)=>row.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.Number?v.GetDecimal():null;
    internal static bool Flag(JsonElement row,string field)=>row.TryGetProperty(field,out var v)&&v.ValueKind==JsonValueKind.True;
    private static int? Int(JsonElement row,string field)=>(int?)Number(row,field);
    internal static string Key(JsonElement row)=>Text(row,"key")??throw new InvalidDataException("A manifest natural key is required.");
    private DateOnly Date(JsonElement row,string field)=>State.FrozenDay.AddDays((int)(Number(row,field)??throw new InvalidDataException(field)));
    private DateOnly? OptionalDate(JsonElement row,string field)=>Number(row,field) is {} offset?State.FrozenDay.AddDays((int)offset):null;

    public static IReadOnlyList<string> Preflight(DevelopmentDemoDataManifest manifest,bool forApply=false)
    {
        var errors=manifest.ValidateStructure().Concat(manifest.ValidateAcquisition()).ToList();
        if(forApply&&manifest.FrozenDay is null)errors.Add("FROZEN_DAY_REQUIRED");
        if(forApply&&Text(manifest.Blueprint,"executionGo")!=InventoryDevelopmentFixture.Revision2Go)errors.Add("EXECUTION_GO_REQUIRED");
        return errors;
    }

    public async Task<DemoRunReport> Run(DemoExecutionMode mode,CancellationToken ct=default)
    {
        var source=DevelopmentDemoDataManifest.Load(options.ManifestPath);
        if(mode==DemoExecutionMode.DryRun)return new("DRY_RUN",source.BusinessCount,Preflight(source));
        DemandAuthority();
        // Validate the complete plan/license/individual-series evidence BEFORE any Identity or business DML.
        var sourceErrors=Preflight(source);if(sourceErrors.Count!=0)return new("BLOCKED_BEFORE_WRITES",0,sourceErrors);
        Directory.CreateDirectory(PrivateDirectory);
        // A second APPLY/VERIFY/RETIRE process may not race the same durable command journal.
        await using var lease=new FileStream(Path.Combine(PrivateDirectory,"execution.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);
        await AssertTarget(ct);
        var frozenPath=Path.Combine(PrivateDirectory,"execution-manifest.json");
        if(File.Exists(StatePath))
        {
            State=JsonSerializer.Deserialize<DemoRunState>(await File.ReadAllTextAsync(StatePath,ct))??throw new InvalidDataException("Missing execution state.");
            Manifest=DevelopmentDemoDataManifest.Load(frozenPath);
            if(State.Go!=InventoryDevelopmentFixture.Revision2Go||State.DatasetId!=source.DatasetId||State.ManifestSha256!=Manifest.SourceSha256||State.FrozenDay!=Manifest.FrozenDay)throw new InvalidDataException("Frozen execution identity changed.");
            var candidate=JsonNode.Parse(source.Blueprint.GetRawText())!;candidate["D"]=State.FrozenDay.ToString("yyyy-MM-dd");candidate["executionGo"]=State.Go;
            if(State.CopyAmendmentSha256 is not null||mode==DemoExecutionMode.RefreshCopy)
            {
                if(State.Phase!="IMPORTED"||!JsonNode.DeepEquals(candidate,RefreshCopyPlan(Manifest.Blueprint)))throw new InvalidDataException("Only the Human-requested display wording amendment may differ from the retained original plan.");
                Manifest=DevelopmentDemoDataManifest.FromJson(candidate.ToJsonString(new(){WriteIndented=true}));
                if(State.CopyAmendmentSha256 is not null&&State.CopyAmendmentSha256!=Manifest.SourceSha256)throw new InvalidDataException("Display wording amendment drifted.");
            }
            else if(JsonNode.DeepEquals(candidate,JsonNode.Parse(Manifest.Blueprint.GetRawText()))==false)throw new InvalidDataException("Source/acquisition plan changed after freeze; no silent rebase.");
        }
        else
        {
            if(mode!=DemoExecutionMode.Apply)throw new InvalidOperationException("No imported cohort exists to verify or retire.");
            await AssertNewNaturalKeys(source,ct);
            State.FrozenDay=HotelToday();var frozen=JsonNode.Parse(source.Blueprint.GetRawText())!;frozen["D"]=State.FrozenDay.ToString("yyyy-MM-dd");frozen["executionGo"]=State.Go;
            await AtomicWrite(frozenPath,frozen.ToJsonString(new(){WriteIndented=true}),ct);Manifest=DevelopmentDemoDataManifest.Load(frozenPath);State.ManifestSha256=Manifest.SourceSha256;
            State.OriginalRows=await Snapshot(options.SetupConnection,State.FingerprintSalt,ct);
            State.AuthorizedSmokeRows=await ApprovedSmokeRows(ct);await Save(ct);
        }
        var errors=Preflight(Manifest,true);if(errors.Count!=0)throw new InvalidDataException(string.Join(";",errors.Take(12)));
        ValidateOwnedState();
        BuildServices();
        await using(var db=Fresh())
        {
            var admin=await db.Users.AsNoTracking().SingleAsync(x=>x.Id==CanonicalAdmin,ct);
            Admin=new(admin.Id,admin.SecurityStamp??"","ADMIN",new string('0',64),"DEMOH01");
            if(admin.AccountStatus!="ACTIVE"||await db.UserRoles.CountAsync(x=>x.UserId==admin.Id,ct)!=1||!await(from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where ur.UserId==admin.Id&&r.NormalizedName=="ADMIN" select ur).AnyAsync(ct))throw new UnauthorizedAccessException("The authorized import initiator must remain an active canonical Admin.");
        }
        if(mode==DemoExecutionMode.Retire){if(State.Phase!="RETIRED")await Retire(ct);return new(State.Phase,State.Ids.Count+State.Commands.Count(x=>x.Key.StartsWith("Link:",StringComparison.Ordinal)&&x.Value.Done),await Preservation(ct));}
        if(State.Phase=="RETIRED")throw new InvalidOperationException("Retirement is final for this cohort; APPLY cannot restore it silently.");
        if(mode==DemoExecutionMode.Apply&&State.Phase=="RETIRING_IDENTITIES")throw new InvalidOperationException("Complete the recorded retirement; APPLY cannot resume a retiring cohort.");
        if(mode==DemoExecutionMode.Apply)
        {
            // Download and process validation is non-SQL and completes for ALL assets before initializing identities.
            await DevelopmentDemoMediaIngestor.Prepare(Manifest,RawDirectory,Provider.GetRequiredService<IPetImageProcessor>(),ct);
            await InitializeIdentities(ct);await InventoryAndPrices(ct);await OwnerProfiles(ct);
            foreach(var slot in Manifest.Rows("mediaSlots"))await DevelopmentDemoMediaIngestor.Ingest(this,slot,ct);
            await FinishInventory(ct);State.Phase="IMPORTED";await Save(ct);
        }
        if(mode==DemoExecutionMode.RefreshCopy)await RefreshDisplayCopy(ct);
        await using var runtime=Fresh();await using var history=HistoricalRead();
        var verification=await DevelopmentDemoDataVerifier.Verify(runtime,history,Manifest,State.Ids,ct);
        var assetIds=State.Ids.Where(x=>x.Key.StartsWith("MediaAsset:",StringComparison.Ordinal)).Select(x=>x.Value).ToArray();
        var stored=await DevelopmentDemoDataVerifier.VerifyStoredMedia(Provider.GetRequiredService<IPetMediaStore>(),Provider.GetRequiredService<IRoomCatalogMediaStore>(),await runtime.MediaAssets.AsNoTracking().Where(x=>assetIds.Contains(x.Id)).ToArrayAsync(ct),ct);
        var findings=verification.Errors.Concat(stored).Concat(await Preservation(ct)).ToArray();
        var report=new DemoRunReport(findings.Length==0?"SQL_VERIFIED_MEDIA_BROWSER_PENDING":"VERIFICATION_FAILED",verification.BusinessCount,findings);
        await AtomicWrite(Path.Combine(options.OutputDirectory,"verification.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}),ct);
        await AtomicWrite(Path.Combine(options.OutputDirectory,"dataset-counts.json"),JsonSerializer.Serialize(new
        {
            State.DatasetId,State.RunId,State.FrozenDay,State.ManifestSha256,report.Phase,report.BusinessRecords,
            verification.Counts,Findings=findings,CurrentPlanSha256=Manifest.SourceSha256,State.CopyAmendmentSha256,PreexistingRowsChecked=State.OriginalRows.Count,
            ExactApprovedSmokeLifecycleRows=State.AuthorizedSmokeRows.Count,PhysicalFilesChecked=assetIds.Length*2,
            CanonicalAndLegacyPreservation=findings.All(x=>!x.StartsWith("PREEXISTING_ROW_CHANGED:",StringComparison.Ordinal)),
            DatabaseGuid="53a98005-ef14-4f87-b41d-4aab688ae9d7",Runtime="pethotel_app",DdlExecuted=false,PermissionsChanged=false
        },new JsonSerializerOptions{WriteIndented=true}),ct);
        return report;
    }

    private void DemandAuthority()
    {
        if(Environment.GetEnvironmentVariable("G01_DEV_SQL_GO")!=InventoryDevelopmentFixture.Revision2Go||Environment.GetEnvironmentVariable("G01_DEV_SQL_GOVERNANCE")!=InventoryDevelopmentFixture.Revision2Governance)throw new UnauthorizedAccessException("The recorded revision-2 GO is required.");
        var output=Path.GetFullPath(options.OutputDirectory).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!output.StartsWith(@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Task-owned evidence root required.");
        var runtime=new SqlConnectionStringBuilder(options.RuntimeConnection);var setup=new SqlConnectionStringBuilder(options.SetupConnection);
        if(runtime.DataSource!="."||setup.DataSource!="."||runtime.InitialCatalog!="PetHotel"||setup.InitialCatalog!="PetHotel"||runtime.IntegratedSecurity||runtime.UserID!="pethotel_app"||!setup.IntegratedSecurity)throw new InvalidDataException("Exact Development principals required.");
        var publicRoot=Path.Combine(RepositoryRoot,"src","PetHotel.Web","wwwroot");
        foreach(var root in new[]{options.RoomMediaRoot,options.PetMediaRoot})if(Path.GetFullPath(root).StartsWith(publicRoot,StringComparison.OrdinalIgnoreCase)||Path.GetFullPath(root).Contains("browser-smoke",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Persistent existing private stores must be outside wwwroot and smoke storage.");
        if(Path.GetFullPath(options.RoomMediaRoot).TrimEnd('\\')==Path.GetFullPath(options.PetMediaRoot).TrimEnd('\\'))throw new InvalidDataException("Public and private media roots must remain separate.");
    }

    private async Task AssertTarget(CancellationToken ct)
    {
        await using var db=HistoricalRead();await db.Database.OpenConnectionAsync(ct);await using var query=db.Database.GetDbConnection().CreateCommand();
        query.CommandText="SELECT COUNT(*) FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7' AND CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))=N'LAPTOP-OP60JBSA'";
        if(Convert.ToInt32(await query.ExecuteScalarAsync(ct))!=1)throw new InvalidOperationException("Development database identity mismatch.");
        var migrations=(await db.Database.GetAppliedMigrationsAsync(ct)).ToArray();if(!migrations.SequenceEqual(new[]{"20261027115638_InitialBootstrap","20261031050445_GlobalSchemaBaselineV1_1","20261105143630_AddUserAvatar","20261107135354_AddPetPhotoAlbum"})||db.Database.HasPendingModelChanges())throw new InvalidOperationException("Unexpected migration/model; this GO authorizes no DDL.");
        await using var app=Fresh();await app.Database.OpenConnectionAsync(ct);await using var login=app.Database.GetDbConnection().CreateCommand();login.CommandText="SELECT ORIGINAL_LOGIN()";if(Convert.ToString(await login.ExecuteScalarAsync(ct))!="pethotel_app")throw new InvalidOperationException("Wrong runtime principal.");
    }

    private void BuildServices()
    {
        var configuration=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{{"ConnectionStrings:PetHotelDb",options.RuntimeConnection},{"Uploads:RoomCatalogRoot",options.RoomMediaRoot},{"Uploads:PetMediaRoot",options.PetMediaRoot}}).Build();
        var services=new ServiceCollection();services.AddLogging();services.AddInfrastructure(configuration);services.AddSingleton<TimeProvider>(TimeProvider.System);services.AddSingleton<IHostEnvironment>(new DemoEnvironment());services.Replace(ServiceDescriptor.Singleton<IPetCodeGenerator>(petCodes));Provider=services.BuildServiceProvider();
    }

    internal static string RefreshCopy(string value,string field)
    {
        if(field is "Name" or "TierName")return value.Replace(" · Minh họa","",StringComparison.Ordinal).Replace(" minh họa","",StringComparison.Ordinal).Replace(" Minh họa","",StringComparison.Ordinal).Trim();
        return value.Replace("minh họa","tham khảo",StringComparison.Ordinal).Replace("Minh họa","Tham khảo",StringComparison.Ordinal).Replace("MINH HỌA","THAM KHẢO",StringComparison.Ordinal);
    }
    private static JsonNode RefreshCopyPlan(JsonElement original)
    {
        var root=JsonNode.Parse(original.GetRawText())!;
        void Visit(JsonNode node)
        {
            if(node is JsonObject obj)foreach(var item in obj.ToArray())
            {if(item.Value is JsonValue value&&value.TryGetValue<string>(out var text))obj[item.Key]=RefreshCopy(text,item.Key);else if(item.Value is {} child)Visit(child);}
            else if(node is JsonArray array)foreach(var child in array)if(child is not null)Visit(child);
        }
        Visit(root);return root;
    }
    private async Task RefreshDisplayCopy(CancellationToken ct)
    {
        const string authority="HUMAN-2026-11-10-COPY-01";
        if(Environment.GetEnvironmentVariable("G01_COPY_TEXT_AUTHORITY")!=authority)throw new UnauthorizedAccessException("The direct Human wording instruction must be explicitly selected.");
        // Reuse the real G4 junction operation, including its existing permissions,
        // rowversion intent and transaction/audit guards; never grant UPDATE to seed copy.
        foreach(var link in Manifest.Rows("roomTypeAmenities"))
        {
            var typeKey=Text(link,"RoomType")!;var amenityKey=Text(link,"Amenity")!;var type=Id("RoomType",typeKey);var amenity=Id("Amenity",amenityKey);
            await using var read=Fresh();var current=await read.RoomTypeAmenities.AsNoTracking().SingleAsync(x=>x.RoomTypeId==type&&x.AmenityId==amenity,ct);
            var next=RefreshCopy(current.Note??"","Note");var step="DisplayCopyLink:"+typeKey+":"+amenityKey;
            if(next!=current.Note||State.Commands.ContainsKey(step))await InventoryStep(step,"INV_LINKS_CHANGED",type,t=>Inventory.LinkAmenity(Admin,type,amenity,true,next,t,ct),null,ct);
        }
        await using var db=Fresh();await using var tx=await db.Database.BeginTransactionAsync(ct);await Locks(db,true,ct);
        if(!await Provider.GetRequiredService<InventoryWriteScope>().Authorized(db,Admin,true,ct))throw new UnauthorizedAccessException("Display copy initiator is no longer authorized.");
        var correlation=Correlation("DISPLAY_COPY_COMPLETION");
        var exists=await db.AuditLogs.AnyAsync(x=>x.ActionCode=="DEMO_H01_DISPLAY_COPY_COMPLETED"&&x.CorrelationId==correlation&&x.ActorUserId==Admin.Id,ct);
        var changed=0;
        if(!exists)
        {
            Guid[] Ids(string kind)=>State.Ids.Where(x=>x.Key.StartsWith(kind+":",StringComparison.Ordinal)).Select(x=>x.Value).ToArray();
            var ownerIds=Ids("CustomerProfile").Append(CanonicalOwner).ToArray();
            var ownerUsers=await db.CustomerProfiles.AsNoTracking().Where(x=>ownerIds.Contains(x.Id)).Select(x=>x.UserId).ToArrayAsync(ct);
            await db.Users.FromSqlRaw("SELECT * FROM dbo.AspNetUsers WITH (UPDLOCK,HOLDLOCK)").Where(x=>ownerUsers.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync(ct);
            await db.CustomerProfiles.FromSqlRaw("SELECT * FROM dbo.CustomerProfile WITH (UPDLOCK,HOLDLOCK)").Where(x=>ownerIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync(ct);
            var petIds=Ids("Pet");var pets=await db.Pets.FromSqlRaw("SELECT * FROM dbo.Pet WITH (UPDLOCK,HOLDLOCK)").Where(x=>petIds.Contains(x.Id)).OrderBy(x=>x.Id).ToArrayAsync(ct);
            var typeIds=Ids("RoomType");var rooms=Ids("Room");var amenities=Ids("Amenity");var rates=Ids("RoomPricingTier");var fees=Ids("SurchargeRule");var contacts=Ids("EmergencyContact");var photos=Ids("RoomTypeMedia");var albums=Ids("PetPhoto");
            var entities=new List<object>();entities.AddRange(pets);
            var newProfiles=Ids("CustomerProfile");entities.AddRange(await db.CustomerProfiles.Where(x=>newProfiles.Contains(x.Id)).ToArrayAsync(ct));
            entities.AddRange(await db.RoomTypes.Where(x=>typeIds.Contains(x.Id)).ToArrayAsync(ct));entities.AddRange(await db.Rooms.Where(x=>rooms.Contains(x.Id)).ToArrayAsync(ct));
            entities.AddRange(await db.Amenities.Where(x=>amenities.Contains(x.Id)).ToArrayAsync(ct));entities.AddRange(await db.RoomPricingTiers.Where(x=>rates.Contains(x.Id)).ToArrayAsync(ct));entities.AddRange(await db.SurchargeRules.Where(x=>fees.Contains(x.Id)).ToArrayAsync(ct));
            entities.AddRange(await db.EmergencyContacts.Where(x=>contacts.Contains(x.Id)).ToArrayAsync(ct));entities.AddRange(await db.RoomTypeMedias.Where(x=>photos.Contains(x.Id)).ToArrayAsync(ct));entities.AddRange(await db.Set<PetPhoto>().Where(x=>albums.Contains(x.MediaAssetId)&&petIds.Contains(x.PetId)).ToArrayAsync(ct));
            var blocks=Ids("RoomMaintenanceBlock");entities.AddRange(await db.RoomMaintenanceBlocks.Where(x=>blocks.Contains(x.Id)).ToArrayAsync(ct));
            var fields=new HashSet<string>(StringComparer.Ordinal){"Name","FullName","Relationship","AddressLine","City","District","InternalStaffNote","ShortSummary","Description","SuitabilityNote","Notes","Note","RoomSpecificNote","Reason","TierName","Caption"};
            foreach(var entity in entities)foreach(var property in db.Entry(entity).Properties.Where(x=>x.Metadata.ClrType==typeof(string)&&fields.Contains(x.Metadata.Name)))
                if(property.CurrentValue is string text&&RefreshCopy(text,property.Metadata.Name) is {} updated&&updated!=text){property.CurrentValue=updated;changed++;}
            db.AuditLogs.Add(Audit("DEMO_H01_DISPLAY_COPY_COMPLETED","DevelopmentDataset",Guid.Empty,correlation,authority+"; complete direct Human wording instruction including synthetic profile/contact display fields; source classification, money, ownership, history and files retained. Changed text fields="+changed));
            await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);
        // The first execution manifest is historical evidence and is never rewritten.
        await AtomicWrite(Path.Combine(PrivateDirectory,"execution-manifest-copy-amendment.json"),Manifest.Blueprint.GetRawText(),ct);
        State.CopyAmendmentSha256=Manifest.SourceSha256;await Save(ct);
    }

    private async Task AssertNewNaturalKeys(DevelopmentDemoDataManifest source,CancellationToken ct)
    {
        await using var db=Fresh();
        var emails=source.Rows("customers").Select(x=>Text(x,"Email")!.ToUpperInvariant()).ToArray();
        var petCodes=source.Rows("pets").Select(x=>Text(x,"PetCode")!).ToArray();
        var typeCodes=source.Rows("roomTypes").Select(x=>Text(x,"Code")!).ToArray();var slugs=source.Rows("roomTypes").Select(x=>Text(x,"Slug")!).ToArray();
        var roomCodes=source.Rows("rooms").Select(x=>Text(x,"RoomCode")!).ToArray();var amenityCodes=source.Rows("amenities").Select(x=>Text(x,"Code")!).ToArray();var feeCodes=source.Rows("surchargeRules").Select(x=>Text(x,"Code")!).ToArray();
        if(await db.Users.AnyAsync(x=>emails.Contains(x.NormalizedEmail!),ct)||await db.Pets.AnyAsync(x=>petCodes.Contains(x.PetCode),ct)||await db.RoomTypes.AnyAsync(x=>typeCodes.Contains(x.Code)||slugs.Contains(x.Slug),ct)||await db.Rooms.AnyAsync(x=>roomCodes.Contains(x.RoomCode),ct)||await db.Amenities.AnyAsync(x=>amenityCodes.Contains(x.Code),ct)||await db.SurchargeRules.AnyAsync(x=>feeCodes.Contains(x.Code),ct))throw new InvalidOperationException("A natural identifier already exists outside this execution journal; no legacy/retired record can be adopted or overwritten.");
        foreach(var row in source.Rows("emergencyContacts").Where(x=>Text(x,"owner")=="CUSTOMER_CANONICAL"))
        {var name=Text(row,"FullName");var phone=Text(row,"PhoneNumber");if(await db.EmergencyContacts.AnyAsync(x=>x.CustomerId==CanonicalOwner&&x.FullName==name&&x.PhoneNumber==phone,ct))throw new InvalidOperationException("A canonical demo contact already exists outside the journal; reconcile rather than append a duplicate.");}
    }

    private async Task InitializeIdentities(CancellationToken ct)
    {
        if(!OperatingSystem.IsWindows())throw new PlatformNotSupportedException("Development setup and private credential protection require the authorized Windows machine.");
        if(State.Commands.GetValueOrDefault("IDENTITIES")?.Done==true)return;
        var credentialsPath=Path.Combine(PrivateDirectory,"customer-credentials.dpapi");Dictionary<string,string> credentials;
        if(File.Exists(credentialsPath)){var encrypted=await File.ReadAllBytesAsync(credentialsPath,ct);var clear=ProtectedData.Unprotect(encrypted,null,DataProtectionScope.CurrentUser);try{credentials=JsonSerializer.Deserialize<Dictionary<string,string>>(clear)!;}finally{CryptographicOperations.ZeroMemory(clear);}}
        else{credentials=Manifest.Rows("customers").ToDictionary(Key,_=>Convert.ToHexString(RandomNumberGenerator.GetBytes(24))+"a!");var bytes=JsonSerializer.SerializeToUtf8Bytes(credentials);try{await File.WriteAllBytesAsync(credentialsPath,ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser),ct);}finally{CryptographicOperations.ZeroMemory(bytes);}}
        await using var setup=HistoricalRead();await using var tx=await setup.Database.BeginTransactionAsync(ct);await Locks(setup,false,ct);
        if(!await Provider.GetRequiredService<InventoryWriteScope>().Authorized(setup,Admin,true,ct))throw new UnauthorizedAccessException("Identity initialization initiator is no longer authorized.");
        var correlation=Correlation("IDENTITIES");var exists=await setup.AuditLogs.AnyAsync(x=>x.ActionCode=="DEMO_H01_IDENTITIES_CREATED"&&x.CorrelationId==correlation&&x.ActorUserId==Admin.Id,ct);
        var role=await setup.Roles.SingleAsync(x=>x.NormalizedName=="CUSTOMER",ct);
        foreach(var row in Manifest.Rows("customers"))
        {
            var key=Key(row);var userId=StableId("User:"+key);var profileId=StableId("CustomerProfile:"+key);var email=Text(row,"Email")!;
            if(exists)
            {
                var user=await setup.Users.AsNoTracking().SingleAsync(x=>x.Id==userId&&x.Email==email,ct);
                if(new PasswordHasher<ApplicationUser>().VerifyHashedPassword(user,user.PasswordHash!,credentials[key])==PasswordVerificationResult.Failed||await setup.UserRoles.CountAsync(x=>x.UserId==user.Id,ct)!=1||!await setup.UserRoles.AnyAsync(x=>x.UserId==user.Id&&x.RoleId==role.Id,ct)||!await setup.CustomerProfiles.AnyAsync(x=>x.Id==profileId&&x.UserId==user.Id,ct))throw new InvalidOperationException("Recorded identity batch does not match; no adoption or password reset.");
            }
            else
            {
                if(await setup.Users.AnyAsync(x=>x.Id==userId||x.NormalizedEmail==email.ToUpperInvariant(),ct)||await setup.CustomerProfiles.AnyAsync(x=>x.Id==profileId,ct))throw new InvalidOperationException("Existing Identity rows cannot be adopted.");
                var now=DateTime.UtcNow;var user=new ApplicationUser{Id=userId,UserName=email,NormalizedUserName=email.ToUpperInvariant(),Email=email,NormalizedEmail=email.ToUpperInvariant(),FullName=Text(row,"FullName")!,EmailConfirmed=Flag(row,"EmailConfirmed"),AccountStatus="ACTIVE",SecurityStamp=Guid.NewGuid().ToString("N"),ConcurrencyStamp=Guid.NewGuid().ToString("N"),CreatedAtUtc=now,UpdatedAtUtc=now,LockoutEnabled=true};user.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(user,credentials[key]);setup.Users.Add(user);setup.UserRoles.Add(new(){UserId=userId,RoleId=role.Id});
                setup.CustomerProfiles.Add(new(){Id=profileId,UserId=userId,City=Text(row,"City"),District=Text(row,"District"),AddressLine=Text(row,"AddressLine"),PreferredContactMethod="PHONE",CreatedAtUtc=now,UpdatedAtUtc=now});
            }
            State.Ids["User:"+key]=userId;State.Ids["CustomerProfile:"+key]=profileId;
        }
        if(!exists)
        {
            if(!await setup.StaffProfiles.AnyAsync(x=>x.UserId==CanonicalStaff,ct))
            {
                var staff=await setup.Users.SingleAsync(x=>x.Id==CanonicalStaff&&x.AccountStatus=="ACTIVE",ct);
                if(await(from ur in setup.UserRoles join r in setup.Roles on ur.RoleId equals r.Id where ur.UserId==staff.Id&&r.NormalizedName=="STAFF" select ur).CountAsync(ct)!=1||await setup.UserRoles.CountAsync(x=>x.UserId==staff.Id,ct)!=1)throw new InvalidOperationException("Canonical Staff membership changed.");
                setup.StaffProfiles.Add(new(){Id=StableId("ConditionalCanonicalStaff"),UserId=staff.Id,StaffCode="DEMO-H01-STAFF",IsActiveDuty=true,CreatedByUserId=Admin.Id,CreatedAtUtc=DateTime.UtcNow,UpdatedAtUtc=DateTime.UtcNow});
            }
            setup.AuditLogs.Add(Audit("DEMO_H01_IDENTITIES_CREATED","DevelopmentDataset",Guid.Empty,correlation,"Scoped initialization of 90 synthetic CUSTOMER accounts/profiles; existing canonical credentials and roles preserved."));
            await setup.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);State.Commands["IDENTITIES"]=new(){Done=true};await Save(ct);
        await using var runtime=Fresh();runtime.AuditLogs.Add(Audit("DEMO_H01_IMPORT_STARTED","DevelopmentDataset",Guid.Empty,Correlation("IMPORT"),"Human-approved delegated owner-context import; canonical Admin is the actual initiator; no customer website action is implied."));await runtime.SaveChangesAsync(ct);
    }

    private async Task InventoryAndPrices(CancellationToken ct)
    {
        foreach(var row in Manifest.Rows("roomTypes"))
        {
            var key=Key(row);var input=new TypeInput(Text(row,"Code")!,Text(row,"Name")!,Text(row,"Slug")!,Text(row,"ShortSummary")!,Text(row,"Description")!,Text(row,"TargetSpecies")!,Number(row,"MinWeightKg")!.Value,Number(row,"MaxWeightKg")!.Value,Number(row,"MaxCombinedWeightKg"),Int(row,"MaxHeightCm"),Number(row,"AreaSqm")!.Value,Int(row,"LengthCm"),Int(row,"WidthCm"),Int(row,"HeightCm"),Int(row,"MaxSlotsPerRoom")!.Value,Text(row,"SuitabilityNote"),0);
            await InventoryStep("Type:"+key,"INV_TYPE_CREATED",Guid.Empty,t=>Inventory.SaveType(Admin,null,input,t,ct),"RoomType:"+key,ct);
        }
        foreach(var row in Manifest.Rows("rooms"))
        {
            var key=Key(row);var type=Id("RoomType",Text(row,"RoomType")!);var input=new RoomInput(type,Text(row,"RoomCode")!,Text(row,"FloorOrZone")!,Int(row,"SlotCapacity")!.Value,Text(row,"Notes"));
            var id=await InventoryStep("Room:"+key,"INV_ROOM_CREATED",type,t=>Inventory.SaveRoom(Admin,null,input,t,ct),"Room:"+key,ct);
            await InventoryStep("Ready:"+key,"INV_ROOM_READY",id,t=>Inventory.RoomAction(Admin,id,"Ready",t,inspected:true,ct:ct),null,ct);
        }
        foreach(var row in Manifest.Rows("amenities"))
        {var key=Key(row);var input=new AmenityInput(Text(row,"Code")!,Text(row,"Name")!,Text(row,"Category")!,Text(row,"IconKey"),Flag(row,"IsFilterable"),Flag(row,"IsActive"));await InventoryStep("Amenity:"+key,"INV_AMENITY_CHANGED",Guid.Empty,t=>Inventory.SaveAmenity(Admin,null,input,t,ct),"Amenity:"+key,ct);}
        foreach(var row in Manifest.Rows("roomTypeAmenities"))
        {var type=Text(row,"RoomType")!;var amenity=Text(row,"Amenity")!;var id=Id("RoomType",type);await InventoryStep("Link:"+type+":"+amenity,"INV_LINKS_CHANGED",id,t=>Inventory.LinkAmenity(Admin,id,Id("Amenity",amenity),true,"Tiện nghi minh họa trong bộ demo Development.",t,ct),null,ct);}
        foreach(var row in Manifest.Rows("pricingTiers"))
        {
            var key=Key(row);var type=Id("RoomType",Text(row,"RoomType")!);var input=new RateInput(Text(row,"TierName")!,Number(row,"MinWeightKg")!.Value,Number(row,"MaxWeightKg")!.Value,Number(row,"PricePerNightVnd")!.Value,Number(row,"AdditionalPetPricePerNightVnd"),Number(row,"PricePerNightVnd")==0||Number(row,"AdditionalPetPricePerNightVnd")==0,Text(row,"ZeroReason"));
            await InventoryStep("Rate:"+key,"PRICE_RATE_CREATED",type,t=>Pricing.Add(Admin,type,input,Date(row,"EffectiveFromOffsetDays"),OptionalDate(row,"EffectiveToOffsetDays"),t,ct),"RoomPricingTier:"+key,ct);
        }
        foreach(var row in Manifest.Rows("surchargeRules"))
        {
            var key=Key(row);var input=new SurchargeInput(Text(row,"Code")!,Text(row,"Name")!,Text(row,"Category")!,Text(row,"CalculationMethod")!,Number(row,"FlatAmountVnd"),Number(row,"RatePercent"),OptionalDate(row,"EffectiveFromOffsetDays"),OptionalDate(row,"EffectiveToOffsetDays"),TimeOnly.TryParse(Text(row,"ApplicableStartTime"),out var start)?start:null,TimeOnly.TryParse(Text(row,"ApplicableEndTime"),out var end)?end:null,Text(row,"Description"),true);
            await InventoryStep("Surcharge:"+key,"PRICE_SURCHARGE_CREATED",Guid.Empty,t=>Pricing.Surcharge(Admin,null,input,"Create","Biểu phí minh họa Development đã được Human duyệt.",t,ct),"SurchargeRule:"+key,ct);
        }
    }

    private async Task OwnerProfiles(CancellationToken ct)
    {
        foreach(var row in Manifest.Rows("emergencyContacts"))
        {
            await Delegated(async _=>
            {
            var key=Key(row);var actor=await OwnerActor(Text(row,"owner")!,"Contact:"+key,ct);
            if(!State.Ids.ContainsKey("EmergencyContact:"+key))
            {
                var prior=await PetAudit(actor,"CONTACT_CREATED",ct);
                if(prior is null){var list=await Contacts.ListContacts(actor,ct:ct);Demand(list.Status);var result=await Contacts.CreateContact(actor,new(Text(row,"FullName"),Text(row,"Relationship"),Text(row,"PhoneNumber"),Text(row,"AlternatePhone"),Text(row,"Notes")),list.Data!.Version,ct:ct);Demand(result.Status);prior=await PetAudit(actor,"CONTACT_CREATED",ct);}
                State.Ids["EmergencyContact:"+key]=prior??throw new IOException("Contact commit is not yet proven; stop and reconcile the same correlation.");await Save(ct);
            }
            return true;
            },ct);
        }
        foreach(var row in Manifest.Rows("pets"))
        {
            await Delegated(async _=>
            {
            var key=Key(row);var actor=await OwnerActor(Text(row,"owner")!,"Pet:"+key,ct);if(State.Ids.ContainsKey("Pet:"+key))return true;
            var prior=await PetAudit(actor,"PET_CREATED",ct);
            if(prior is null)
            {
                var list=await Pets.List(actor,ct:ct);Demand(list.Status);var preferred=Text(row,"PreferredContactNaturalKey") is {} contact?Id("EmergencyContact",contact):(Guid?)null;
                var input=new PetInput(Text(row,"Name"),Text(row,"Species"),Text(row,"Sex"),Number(row,"WeightKg"),Text(row,"Breed"),row.TryGetProperty("IsNeutered",out var neutered)&&neutered.ValueKind is JsonValueKind.True or JsonValueKind.False?neutered.GetBoolean():null,null,Int(row,"AgeMonths"),Text(row,"CoatColor"),Text(row,"MicrochipNumber"),preferred);
                petCodes.Current=Text(row,"PetCode");try{var result=await Pets.Create(actor,input,list.Data!.OwnerVersion,ct:ct);Demand(result.Status);}finally{petCodes.Current=null;}
                prior=await PetAudit(actor,"PET_CREATED",ct);
            }
            State.Ids["Pet:"+key]=prior??throw new IOException("Pet commit is not yet proven; no new code or duplicate retry is permitted.");await Save(ct);
            return true;
            },ct);
        }
    }

    internal async Task<T> Delegated<T>(Func<AppDbContext,Task<T>> operation,CancellationToken ct)
    {
        // PET services retain their real Customer transaction/ownership checks. Hold only the initiating
        // Admin invariant/user locks here, before entering that independent Customer transaction.
        // No owner row is locked in this outer context and no HTTP identity/cookie is fabricated.
        await using var authority=Fresh();await using var tx=await authority.Database.BeginTransactionAsync(ct);await Locks(authority,false,ct);
        if(!await Provider.GetRequiredService<InventoryWriteScope>().Authorized(authority,Admin,true,ct))throw new UnauthorizedAccessException("Delegated import initiator is no longer authorized.");
        var result=await operation(authority);await tx.CommitAsync(ct);return result;
    }
    internal async Task RecordDelegatedMedia(AppDbContext authority,string key,Guid asset,Guid subject,CancellationToken ct)
    {
        var correlation=Correlation("MAPMEDIA:"+key);
        var prior=await authority.AuditLogs.SingleOrDefaultAsync(x=>x.ActionCode=="DEMO_H01_MEDIA_IMPORTED"&&x.ActorUserId==Admin.Id&&x.CorrelationId==correlation,ct);
        if(prior is not null){if(prior.EntityType!="MediaAsset"||prior.EntityId!=asset.ToString("D")||prior.ActorRoleSnapshot!="ADMIN")throw new InvalidOperationException("Delegated media audit target conflicts with this command; no silent adoption.");return;}
        authority.AuditLogs.Add(Audit("DEMO_H01_MEDIA_IMPORTED","MediaAsset",asset,correlation,$"Human-approved delegated import. Actual initiator {Admin.Id:D}; owner subject {subject:D}; existing service audit shares the DEMOH01 run prefix. No customer website action is implied."));
        await authority.SaveChangesAsync(ct);
    }

    private async Task FinishInventory(CancellationToken ct)
    {
        foreach(var row in Manifest.Rows("maintenanceBlocks"))
        {
            var key=Key(row);var room=Id("Room",Text(row,"Room")!);var input=new BlockInput("REPAIR_MAINTENANCE",Date(row,"StartOffsetDays"),Date(row,"EndOffsetDays"),"Lịch công việc minh họa Development; không phải sự cố hoặc bảo trì thực tế.");
            var id=await InventoryStep("Block:"+key,"INV_BLOCK_SCHEDULED",room,t=>Inventory.Block(Admin,room,null,"Schedule",input,t,ct:ct),"RoomMaintenanceBlock:"+key,ct);
            var status=Text(row,"FinalStatus");if(status is "IN_PROGRESS" or "COMPLETED")await InventoryStep("Start:"+key,"INV_BLOCK_STARTED",room,t=>Inventory.Block(Admin,room,id,"Start",null,t,ct:ct),null,ct);
            if(status=="COMPLETED")await InventoryStep("Complete:"+key,"INV_BLOCK_COMPLETED",room,t=>Inventory.Block(Admin,room,id,"Complete",null,t,inspected:true,ct:ct),null,ct);
            if(status=="CANCELLED")await InventoryStep("Cancel:"+key,"INV_BLOCK_CANCELLED",room,t=>Inventory.Block(Admin,room,id,"Cancel",null,t,ct:ct),null,ct);
        }
        foreach(var row in Manifest.Rows("rooms").Where(x=>Text(x,"FinalStatus")=="OUT_OF_SERVICE"))
        {var key=Key(row);var room=Id("Room",key);await InventoryStep("OOS:"+key,"INV_ROOM_UPDATED",room,t=>Inventory.RoomAction(Admin,room,"OOS",t,"Phòng mô phỏng tạm ngừng; không phản ánh công suất kinh doanh.",ct:ct),null,ct);}
        foreach(var row in Manifest.Rows("roomTypes").Where(x=>Flag(x,"PublishAfterReadiness")))
        {var key=Key(row);var id=Id("RoomType",key);await InventoryStep("Publish:"+key,"INV_TYPE_PUBLISHED",id,t=>Inventory.TypeAction(Admin,id,"Publish",t,ct:ct),null,ct);}
    }

    internal async Task<Guid> InventoryStep(string key,string action,Guid root,Func<string,Task<InventoryResult>> write,string? recordKey,CancellationToken ct)
    {
        if(State.Commands.TryGetValue(key,out var command)&&command.Done)return command.ResultId??root;
        if(command is not null)
        {
            var intent=JsonSerializer.Deserialize<InventoryIntent>(command.Intent)!;await using var db=Fresh();await using var tx=await db.Database.BeginTransactionAsync(ct);await Locks(db,true,ct);
            var prefix=intent.OperationId.ToString("N")+":";var prior=await db.AuditLogs.AsNoTracking().SingleOrDefaultAsync(x=>x.ActorUserId==Admin.Id&&x.ActionCode==action&&x.CorrelationId!=null&&x.CorrelationId.StartsWith(prefix),ct);
            if(prior is not null){command.Done=true;command.ResultId=Guid.Parse(prior.EntityId!);if(recordKey is not null)State.Ids[recordKey]=command.ResultId.Value;await Save(ct);return command.ResultId.Value;}
        }
        command=new(){Intent=(await Inventory.Form(Admin,action,root,ct)).Intent};State.Commands[key]=command;await Save(ct);
        var result=await write(command.Intent);if(!result.Success)throw new IOException($"{key}: HTTP/service {result.Status}; inspect the durable intent before replay. Commit unknown: {result.CommitUnknown}.");
        command.Done=true;command.ResultId=result.Id??root;if(recordKey is not null)State.Ids[recordKey]=command.ResultId.Value;await Save(ct);return command.ResultId.Value;
    }

    internal async Task<PetActor> OwnerActor(string owner,string operation,CancellationToken ct)
    {
        var id=owner=="CUSTOMER_CANONICAL"?CanonicalCustomer:Id("User",owner);await using var db=Fresh();var user=await db.Users.AsNoTracking().SingleAsync(x=>x.Id==id&&x.AccountStatus=="ACTIVE",ct);
        return new(user.Id,user.SecurityStamp??"","CUSTOMER",Correlation(operation),$"Delegated Development import {State.DatasetId}; initiator {Admin.Id:D}; Human GO {State.Go}. No owner website action is implied.");
    }
    private async Task<Guid?> PetAudit(PetActor actor,string action,CancellationToken ct)
    {
        await using var db=Fresh();var rows=await db.AuditLogs.AsNoTracking().Where(x=>x.ActorUserId==actor.UserId&&x.ActionCode==action&&x.CorrelationId==actor.Correlation).Select(x=>x.EntityId).ToArrayAsync(ct);
        if(rows.Length>1)throw new InvalidOperationException("Duplicate command correlations require reconciliation, not adoption.");return rows.Length==1?Guid.Parse(rows[0]!):null;
    }
    internal Task Save(CancellationToken ct=default)=>AtomicWrite(StatePath,JsonSerializer.Serialize(State,new JsonSerializerOptions{WriteIndented=true}),ct);
    private void ValidateOwnedState()
    {
        if(State.OriginalRows.Count==0)throw new InvalidDataException("The pre-write preservation baseline is required; no rebaseline is permitted.");
        var errors=DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(Manifest,State.Ids).Where(x=>!x.StartsWith("OWNED_ID_MISSING:",StringComparison.Ordinal)).ToList();
        foreach(var pair in State.Ids)
        {
            var kind=pair.Key.Split(':')[0];var table=kind=="User"?"AspNetUsers":kind;
            if(State.OriginalRows.ContainsKey(table+":"+InventoryWriteScope.Digest(new object[]{pair.Value})))errors.Add("PREEXISTING_ID_CANNOT_BE_ADOPTED:"+pair.Key);
        }
        if(errors.Count!=0)throw new InvalidDataException(string.Join(";",errors.Take(12)));
    }
    internal static async Task AtomicWrite(string path,string value,CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);var pending=path+".pending";
        await File.WriteAllTextAsync(pending,value,new UTF8Encoding(false),ct);
        // A short-lived Windows reader/AV handle may delay journal replacement. Retry only
        // that exact file move, never repeat the already committed business operation here.
        for(var attempt=0;;attempt++)
        {
            try{File.Move(pending,path,true);return;}
            catch(Exception error)when(attempt<5&&error is IOException or UnauthorizedAccessException)
            {await Task.Delay(100*(attempt+1),ct);}
        }
    }
    private static Guid StableId(string key)=>new(SHA256.HashData(Encoding.UTF8.GetBytes("PetHotel/DEMO-H01-V1/"+key)).AsSpan(0,16));
    internal static void Demand(int status){if(status is <200 or >=300)throw new IOException("The existing service rejected the import command: "+status);}
    private AuditLog Audit(string action,string entity,Guid id,string correlation,string reason)=>new(){OccurredAtUtc=DateTime.UtcNow,ActorUserId=CanonicalAdmin,ActorType="USER",ActorRoleSnapshot="ADMIN",ActionCode=action,EntityType=entity,EntityId=id==Guid.Empty?State.DatasetId:id.ToString("D"),Summary="Development dataset lifecycle: "+action,Reason=reason,CorrelationId=correlation};
    internal static async Task Locks(AppDbContext db,bool inventory,CancellationToken ct)
    {var manager=new SqlServerApplicationLockManager(db,Microsoft.Extensions.Logging.Abstractions.NullLogger<SqlServerApplicationLockManager>.Instance);var result=await manager.AcquireMultipleAsync(inventory?[ApplicationLockResource.Inventory,ApplicationLockResource.AdminInvariant]:[ApplicationLockResource.AdminInvariant],cancellationToken:ct);if(!result.IsAcquired)throw new IOException("The approved invariant lock could not be acquired.");}
    private static DateOnly HotelToday()=>DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,TimeZoneInfo.FindSystemTimeZoneById(OperatingSystem.IsWindows()?"SE Asia Standard Time":"Asia/Ho_Chi_Minh")).DateTime);
    public async ValueTask DisposeAsync(){if(Provider is not null)await Provider.DisposeAsync();}

    private sealed class DemoPetCodeGenerator:IPetCodeGenerator{public string? Current{get;set;}public string Next()=>Current??throw new InvalidOperationException("Only the current manifest's new PetCode is allowed.");}
    private sealed class DemoEnvironment:IHostEnvironment
    {public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="PetHotel.Web";public string ContentRootPath{get;set;}=Path.Combine(RepositoryRoot,"src","PetHotel.Web");public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}

    // Read-only Windows oracle: every pre-existing row is retained. No raw row/credential is written to evidence.
    internal static async Task<Dictionary<string,string>> Snapshot(string connection,string salt,CancellationToken ct)
    {
        var result=new Dictionary<string,string>(StringComparer.Ordinal);await using var db=new SqlConnection(connection);await db.OpenAsync(ct);
        var tables=new List<(string Name,string[] Keys)>();await using(var query=db.CreateCommand())
        {
            query.CommandText="SELECT t.name,c.name FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id JOIN sys.indexes i ON i.object_id=t.object_id AND i.is_primary_key=1 JOIN sys.index_columns ic ON ic.object_id=i.object_id AND ic.index_id=i.index_id JOIN sys.columns c ON c.object_id=ic.object_id AND c.column_id=ic.column_id WHERE s.name='dbo' ORDER BY t.name,ic.key_ordinal";
            await using var reader=await query.ExecuteReaderAsync(ct);var keys=new Dictionary<string,List<string>>();while(await reader.ReadAsync(ct)){var table=reader.GetString(0);if(!keys.TryGetValue(table,out var list))keys[table]=list=[];list.Add(reader.GetString(1));}tables.AddRange(keys.Select(x=>(x.Key,x.Value.ToArray())));
        }
        foreach(var table in tables)
        {
            await using var query=db.CreateCommand();query.CommandTimeout=30;query.CommandText="SELECT * FROM dbo.["+table.Name.Replace("]","]]",StringComparison.Ordinal)+"]";
            await using var reader=await query.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct))
            {
                var primary=table.Keys.Select(k=>reader[k] is DBNull?null:reader[k]).ToArray();var values=new SortedDictionary<string,object?>(StringComparer.Ordinal);
                var canonicalUser=table.Name=="AspNetUsers"&&reader["Id"] is Guid user&&(user==CanonicalAdmin||user==CanonicalStaff||user==CanonicalCustomer);
                var canonicalProfile=table.Name=="CustomerProfile"&&reader["Id"] is Guid profile&&profile==CanonicalOwner;
                for(var n=0;n<reader.FieldCount;n++){var name=reader.GetName(n);if(canonicalUser&&name is "LastLoginAtUtc" or "ConcurrencyStamp"||canonicalProfile&&name is "UpdatedAtUtc" or "RowVersion")continue;values[name]=reader.IsDBNull(n)?null:reader.GetValue(n);}
                var key=table.Name+":"+InventoryWriteScope.Digest(primary);result.Add(key,InventoryWriteScope.Digest(new{salt,values}));
            }
        }
        return result;
    }
    private async Task<IReadOnlyList<string>> Preservation(CancellationToken ct)
    {
        var current=await Snapshot(options.SetupConnection,State.FingerprintSalt,ct);
        var changed=State.OriginalRows.Where(x=>!current.TryGetValue(x.Key,out var value)||(!State.AuthorizedSmokeRows.Contains(x.Key)&&value!=x.Value)).ToDictionary(x=>x.Key,x=>x.Value);
        var explained=new List<Guid>();
        foreach(var id in new[]{CanonicalAdmin,CanonicalStaff,CanonicalCustomer})
        {
            var key="AspNetUsers:"+InventoryWriteScope.Digest(new object[]{id});
            if(changed.TryGetValue(key,out var original)&&current.ContainsKey(key)&&await ExplainCanonicalLoginTimestamp(id,original,ct)){changed.Remove(key);explained.Add(id);}
        }
        await AtomicWrite(Path.Combine(options.OutputDirectory,"preservation.json"),JsonSerializer.Serialize(new{OriginalRows=State.OriginalRows.Count,ChangedRows=changed.Count,CanonicalAuthenticatedTimestampOnly=explained,CoreValuesOrCredentialsExported=false,Method="Original full row digest must match after changing ONLY UpdatedAtUtc to a prior audited timestamp; no baseline/hash rewrite."}),ct);
        return changed.Keys.Select(x=>"PREEXISTING_ROW_CHANGED:"+x).ToArray();
    }
    private async Task<bool> ExplainCanonicalLoginTimestamp(Guid id,string original,CancellationToken ct)
    {
        // The production login also updates UpdatedAtUtc. Reconstruct the old full digest,
        // rather than exempting a canonical row or silently rebasing preservation evidence.
        await using var db=new SqlConnection(options.SetupConnection);await db.OpenAsync(ct);
        var values=new SortedDictionary<string,object?>(StringComparer.Ordinal);
        await using(var query=db.CreateCommand())
        {
            query.CommandText="SELECT * FROM dbo.AspNetUsers WHERE Id=@id";query.Parameters.AddWithValue("@id",id);
            await using var reader=await query.ExecuteReaderAsync(ct);if(!await reader.ReadAsync(ct))return false;
            for(var n=0;n<reader.FieldCount;n++){var name=reader.GetName(n);if(name is "LastLoginAtUtc" or "ConcurrencyStamp")continue;values[name]=reader.IsDBNull(n)?null:reader.GetValue(n);}
            if(reader["LastLoginAtUtc"] is not DateTime login||values["UpdatedAtUtc"] is not DateTime updated||login!=updated||(int)reader["AccessFailedCount"]!=0||!reader.IsDBNull(reader.GetOrdinal("LockoutEnd")))return false;
        }
        var current=(DateTime)values["UpdatedAtUtc"]!;var dates=new List<DateTime>{(DateTime)values["CreatedAtUtc"]!};
        await using(var query=db.CreateCommand())
        {
            query.CommandText="SELECT TOP(25) OccurredAtUtc FROM dbo.AuditLog WHERE ActorUserId=@id AND ActionCode='AUTH_LOGIN_SUCCESS' ORDER BY OccurredAtUtc DESC";query.Parameters.AddWithValue("@id",id);
            await using var reader=await query.ExecuteReaderAsync(ct);while(await reader.ReadAsync(ct))dates.Add(reader.GetDateTime(0));
        }
        if(!dates.Any(x=>Math.Abs((x-current).TotalSeconds)<5))return false;
        foreach(var day in dates.Where(x=>x<current))for(var milliseconds=0;milliseconds<=2000;milliseconds++)
        {
            values["UpdatedAtUtc"]=day.AddMilliseconds(-milliseconds);
            if(InventoryWriteScope.Digest(new{salt=State.FingerprintSalt,values})==original)return true;
        }
        return false;
    }

    private async Task<HashSet<string>> ApprovedSmokeRows(CancellationToken ct)
    {
        // The separately approved three-account smoke cohort may be reused for populated browser checks.
        // It is never adopted into the 999-row cohort. All original PKs remain in OriginalRows for that guard;
        // only its exact, proven mutable rows have a separate lifecycle oracle. No legacy/audit/role row is exempted.
        var path=@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\evidence\smoke\fixture-ledger.jsonl";
        var entries=File.ReadLines(path).Select(x=>JsonSerializer.Deserialize<JsonElement>(x)).ToArray();
        var starts=entries.Where(x=>x.GetProperty("stage").GetString()=="START"&&x.GetProperty("data").TryGetProperty("Go",out var go)&&go.GetString()==State.Go).Select(x=>x.GetProperty("RunTag").GetString()).Distinct().ToArray();
        if(starts.Length!=1)throw new InvalidDataException("Exactly the already approved smoke cohort must be identifiable.");var tag=starts[0]!;
        var retired=entries.Last(x=>x.GetProperty("RunTag").GetString()==tag&&x.GetProperty("stage").GetString()=="RETIRED").GetProperty("data");
        if(!retired.GetProperty("ForeignDataUnchanged").GetBoolean()||!retired.GetProperty("HistoryRetained").GetBoolean()||!retired.GetProperty("FilesRetained").GetBoolean())throw new InvalidDataException("Smoke retirement/preservation evidence is incomplete.");
        var manifest=retired.GetProperty("PersistedOwnedManifest");var users=manifest.GetProperty("User").EnumerateArray().Select(x=>Guid.Parse(x.GetString()!)).ToArray();
        if(users.Length!=3||users.Contains(CanonicalAdmin)||users.Contains(CanonicalStaff)||users.Contains(CanonicalCustomer))throw new InvalidDataException("Canonical identities may never enter smoke exceptions.");
        await using var db=Fresh();
        if(await db.Users.CountAsync(x=>users.Contains(x.Id)&&x.Email!=null&&x.Email.StartsWith(tag+".")&&x.Email.EndsWith("@example.invalid"),ct)!=3||!await db.AuditLogs.AnyAsync(x=>x.ActionCode=="G01_R2_FIXTURE_INITIALIZED"&&x.EntityId==tag,ct))throw new InvalidDataException("Smoke ownership provenance does not match SQL.");
        var result=new HashSet<string>(StringComparer.Ordinal);
        var map=new Dictionary<string,(string Table,int Limit)>{{"User",("AspNetUsers",3)},{"StaffProfile",("StaffProfile",1)},{"Type",("RoomType",2)},{"Room",("Room",6)},{"Rate",("RoomPricingTier",6)},{"Amenity",("Amenity",4)},{"Surcharge",("SurchargeRule",2)},{"Block",("RoomMaintenanceBlock",4)},{"Asset",("MediaAsset",6)},{"Photo",("RoomTypeMedia",6)},{"Link",("RoomTypeAmenity",12)}};
        foreach(var pair in map)
        {
            if(!manifest.TryGetProperty(pair.Key,out var array))continue;var keys=array.EnumerateArray().Select(x=>x.GetString()!).ToArray();if(keys.Length>pair.Value.Limit)throw new InvalidDataException("Smoke exception budget exceeded.");
            foreach(var key in keys){var ids=key.Split(':').Select(x=>(object)Guid.Parse(x)).ToArray();if(ids.Any(x=>(Guid)x==CanonicalAdmin||(Guid)x==CanonicalStaff||(Guid)x==CanonicalCustomer||(Guid)x==CanonicalOwner))throw new InvalidDataException("Protected identity cannot be a smoke exception.");var originalKey=pair.Value.Table+":"+InventoryWriteScope.Digest(ids);if(!State.OriginalRows.ContainsKey(originalKey))throw new InvalidDataException("Smoke exception is not an original manifest-owned row.");result.Add(originalKey);}
        }
        return result;
    }

    private async Task Retire(CancellationToken ct)
    {
        // Retirement never invokes IPetMediaService.Remove: committed files and all historical links remain.
        await using var db=Fresh();await using var tx=await db.Database.BeginTransactionAsync(ct);await Locks(db,true,ct);
        if(!await Provider.GetRequiredService<InventoryWriteScope>().Authorized(db,Admin,true,ct))throw new UnauthorizedAccessException("Import initiator authorization changed.");
        Guid[] Own(string kind)=>State.Ids.Where(x=>x.Key.StartsWith(kind+":",StringComparison.Ordinal)).Select(x=>x.Value).Distinct().ToArray();
        var types=Own("RoomType");var rooms=Own("Room");var pets=Own("Pet");var contacts=Own("EmergencyContact");var assets=Own("MediaAsset");var amenities=Own("Amenity");var rates=Own("RoomPricingTier");var fees=Own("SurchargeRule");var blocks=Own("RoomMaintenanceBlock");
        await using var history=HistoricalRead();
        var customerProfiles=Own("CustomerProfile");var roomPhotos=Own("RoomTypeMedia");
        var ownerUserIds=Own("User").Append(CanonicalCustomer).Distinct().ToArray();
        foreach(var user in ownerUserIds.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x)))await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK,HOLDLOCK) WHERE Id={user}").SingleAsync(ct);
        var ownerIds=customerProfiles.Append(CanonicalOwner).Distinct().ToArray();
        foreach(var owner in ownerIds.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x)))await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM dbo.CustomerProfile WITH(UPDLOCK,HOLDLOCK) WHERE Id={owner}").SingleAsync(ct);
        foreach(var pet in pets.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x)))await db.Pets.FromSqlInterpolated($"SELECT * FROM dbo.Pet WITH(UPDLOCK,HOLDLOCK) WHERE Id={pet}").SingleAsync(ct);
        var retiredAlready=await db.AuditLogs.AsNoTracking().AnyAsync(x=>x.ActionCode=="DEMO_H01_LOGICALLY_RETIRED"&&x.CorrelationId==Correlation("RETIRE")&&x.ActorUserId==Admin.Id,ct);
        if(!retiredAlready)
        {
        if(await db.Rooms.AnyAsync(x=>types.Contains(x.RoomTypeId)&&!rooms.Contains(x.Id),ct)||await db.RoomAllocations.AnyAsync(x=>rooms.Contains(x.RoomId),ct)||await db.StayRecords.AnyAsync(x=>rooms.Contains(x.AssignedRoomId),ct)||await db.BookingPetItems.AnyAsync(x=>pets.Contains(x.PetId)||types.Contains(x.RequestedRoomTypeId),ct)||await history.BookingChargeLines.AsNoTracking().AnyAsync(x=>x.SourceRuleId!=null&&(rates.Contains(x.SourceRuleId.Value)||fees.Contains(x.SourceRuleId.Value)),ct)||await db.Bookings.AnyAsync(x=>customerProfiles.Contains(x.CustomerId),ct))throw new InvalidOperationException("Foreign operational references prevent retirement.");
        if(await db.Pets.AnyAsync(x=>customerProfiles.Contains(x.CustomerId)&&!pets.Contains(x.Id),ct)||await db.EmergencyContacts.AnyAsync(x=>customerProfiles.Contains(x.CustomerId)&&!contacts.Contains(x.Id),ct)||await db.RoomTypeMedias.AnyAsync(x=>types.Contains(x.RoomTypeId)&&!roomPhotos.Contains(x.Id),ct)||await db.RoomPricingTiers.AnyAsync(x=>types.Contains(x.RoomTypeId)&&!rates.Contains(x.Id),ct)||await db.RoomMaintenanceBlocks.AnyAsync(x=>rooms.Contains(x.RoomId)&&!blocks.Contains(x.Id),ct)||await db.Set<PetPhoto>().AnyAsync(x=>pets.Contains(x.PetId)&&!assets.Contains(x.MediaAssetId),ct))throw new InvalidOperationException("Foreign child records prevent retirement.");
        var plannedLinks=Manifest.Rows("roomTypeAmenities").Where(x=>State.Ids.ContainsKey("RoomType:"+Text(x,"RoomType"))&&State.Ids.ContainsKey("Amenity:"+Text(x,"Amenity"))).Select(x=>(Type:Id("RoomType",Text(x,"RoomType")!),Amenity:Id("Amenity",Text(x,"Amenity")!))).ToHashSet();
        var actualLinks=await db.RoomTypeAmenities.AsNoTracking().Where(x=>types.Contains(x.RoomTypeId)||amenities.Contains(x.AmenityId)).ToArrayAsync(ct);if(actualLinks.Any(x=>!plannedLinks.Contains((x.RoomTypeId,x.AmenityId))))throw new InvalidOperationException("Foreign amenity child link prevents retirement.");
        if(await db.Pets.AnyAsync(x=>!pets.Contains(x.Id)&&(x.PreferredEmergencyContactId!=null&&contacts.Contains(x.PreferredEmergencyContactId.Value)||x.AvatarMediaAssetId!=null&&assets.Contains(x.AvatarMediaAssetId.Value)),ct)||await db.RoomTypeMedias.AnyAsync(x=>assets.Contains(x.MediaAssetId)&&!types.Contains(x.RoomTypeId),ct)||await db.Set<PetPhoto>().AnyAsync(x=>assets.Contains(x.MediaAssetId)&&!pets.Contains(x.PetId),ct)||await db.RoomTypeAmenities.AnyAsync(x=>amenities.Contains(x.AmenityId)&&!types.Contains(x.RoomTypeId),ct))throw new InvalidOperationException("Foreign media/contact/amenity references prevent retirement.");
        var touchedOwners=await db.Pets.Where(x=>pets.Contains(x.Id)).Select(x=>x.CustomerId).Distinct().ToArrayAsync(ct);
        foreach(var owner in touchedOwners.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x)))
        {var profile=await db.CustomerProfiles.FromSqlInterpolated($"SELECT * FROM dbo.CustomerProfile WITH(UPDLOCK,HOLDLOCK) WHERE Id={owner}").SingleAsync(ct);profile.UpdatedAtUtc=DateTime.UtcNow;db.Entry(profile).Property(x=>x.UpdatedAtUtc).IsModified=true;}
        foreach(var room in await db.Rooms.Where(x=>rooms.Contains(x.Id)).ToArrayAsync(ct)){room.IsActive=false;room.OperationalStatus="OUT_OF_SERVICE";}
        foreach(var type in await db.RoomTypes.Where(x=>types.Contains(x.Id)).ToArrayAsync(ct)){type.IsPublished=false;type.IsActive=false;}
        foreach(var pet in await db.Pets.Where(x=>pets.Contains(x.Id)).ToArrayAsync(ct)){pet.IsActive=false;pet.UpdatedAtUtc=DateTime.UtcNow;}
        foreach(var contact in await db.EmergencyContacts.Where(x=>contacts.Contains(x.Id)).ToArrayAsync(ct))contact.IsActive=false;
        foreach(var asset in await db.MediaAssets.Where(x=>assets.Contains(x.Id)).ToArrayAsync(ct)){asset.LifecycleStatus="SOFT_DELETED";asset.DeletedAtUtc=DateTime.UtcNow;}
        foreach(var rate in await db.RoomPricingTiers.Where(x=>rates.Contains(x.Id)).ToArrayAsync(ct))rate.IsActive=false;
        foreach(var fee in await db.SurchargeRules.Where(x=>fees.Contains(x.Id)).ToArrayAsync(ct))fee.IsActive=false;
        foreach(var amenity in await db.Amenities.Where(x=>amenities.Contains(x.Id)).ToArrayAsync(ct))amenity.IsActive=false;
        foreach(var block in await db.RoomMaintenanceBlocks.Where(x=>blocks.Contains(x.Id)).ToArrayAsync(ct)){if(block.Status=="SCHEDULED")block.Status="CANCELLED";if(block.Status=="IN_PROGRESS"){block.Status="COMPLETED";block.CompletedAtUtc=DateTime.UtcNow;}}
        db.AuditLogs.Add(Audit("DEMO_H01_LOGICALLY_RETIRED","DevelopmentDataset",Guid.Empty,Correlation("RETIRE"),"Manifest-owned records retired; no hard delete, legacy mutation, audit deletion or committed file removal."));await db.SaveChangesAsync(ct);
        }
        await tx.CommitAsync(ct);State.Phase="RETIRING_IDENTITIES";await Save(ct);
        await using var setup=HistoricalRead();await using var identityTx=await setup.Database.BeginTransactionAsync(ct);await Locks(setup,false,ct);var users=Own("User");
        if(!await Provider.GetRequiredService<InventoryWriteScope>().Authorized(setup,Admin,true,ct))throw new UnauthorizedAccessException("Identity retirement initiator is no longer authorized.");
        if(!await setup.AuditLogs.AsNoTracking().AnyAsync(x=>x.ActionCode=="DEMO_H01_IDENTITIES_RETIRED"&&x.CorrelationId==Correlation("IDENTITY_RETIRE")&&x.ActorUserId==Admin.Id,ct))
        {
        if(users.Contains(CanonicalAdmin)||users.Contains(CanonicalStaff)||users.Contains(CanonicalCustomer))throw new InvalidOperationException("Canonical identity cannot enter the synthetic retirement set.");
        if(await setup.UserRoles.CountAsync(x=>users.Contains(x.UserId),ct)!=users.Length||await(from ur in setup.UserRoles join role in setup.Roles on ur.RoleId equals role.Id where users.Contains(ur.UserId)&&role.NormalizedName=="CUSTOMER" select ur).CountAsync(ct)!=users.Length)throw new InvalidOperationException("Synthetic role membership changed; retirement cannot assume ownership of the new role.");
        foreach(var id in users.OrderBy(x=>new System.Data.SqlTypes.SqlGuid(x))){var user=await setup.Users.FromSqlInterpolated($"SELECT * FROM dbo.AspNetUsers WITH(UPDLOCK,HOLDLOCK) WHERE Id={id}").SingleAsync(ct);user.AccountStatus="DEACTIVATED";user.DeactivatedAtUtc=DateTime.UtcNow;user.SecurityStamp=Guid.NewGuid().ToString("N");}
        setup.AuditLogs.Add(Audit("DEMO_H01_IDENTITIES_RETIRED","DevelopmentDataset",Guid.Empty,Correlation("IDENTITY_RETIRE"),"Only 90 manifest-owned synthetic CUSTOMER identities deactivated; canonical roles/credentials untouched."));await setup.SaveChangesAsync(ct);
        }
        await identityTx.CommitAsync(ct);State.Phase="RETIRED";await Save(ct);
    }
}
