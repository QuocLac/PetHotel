using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using SkiaSharp;

namespace PetHotel.Tests.Integration.DevelopmentData;

// Pure post-import admission and byte-oracle tests. None create SQL data or certify an import/UAT.
public sealed class DevelopmentDemoDataTests
{
    private static DevelopmentDemoDataManifest Plan([CallerFilePath]string source="") =>
        DevelopmentDemoDataManifest.Load(Path.Combine(Path.GetDirectoryName(source)!,"demo-h01-v1.json"));

    // A local negative clone, never the current source's acquisition state or an execution manifest.
    private static JsonNode PendingPlan()
    {
        var node=JsonNode.Parse(Plan().Blueprint.GetRawText())!;node["D"]=null;node["executionGo"]="PENDING_HUMAN_GO";
        foreach(var slot in node["mediaSlots"]!.AsArray())slot!["AcquisitionStatus"]="TO_CURATE";
        return node;
    }

    private static Dictionary<string,Guid> Owned(DevelopmentDemoDataManifest manifest)
    {
        var ids=DevelopmentDemoDataVerifier.ExpectedOwnershipKeys(manifest).ToDictionary(x=>x,_=>Guid.NewGuid(),StringComparer.Ordinal);
        foreach(var key in ids.Keys.Where(x=>x.StartsWith("PetPhoto:",StringComparison.Ordinal)).ToArray())ids[key]=ids["MediaAsset:"+key[9..]];
        return ids;
    }

    [Fact]
    public void CompleteOwnershipAdmits999RowsWithoutInventingCompositeLinkIds()
    {
        var plan=Plan();var owned=Owned(plan);
        Assert.Empty(DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned));
        Assert.Equal(939,owned.Count);Assert.Equal(775,owned.Values.Distinct().Count());
        Assert.DoesNotContain(owned.Keys,key=>key.StartsWith("RoomTypeAmenity:",StringComparison.Ordinal));
        Assert.Equal(60,plan.Rows("roomTypeAmenities").Count);
    }

    [Fact]
    public void BusinessCountExcludesMembershipsAuditFileCountsAndCanonicalRepair()
    {
        var counts=DevelopmentDemoDataManifest.ExpectedCounts.ToDictionary(x=>x.Key,x=>x.Value,StringComparer.Ordinal);
        counts["AuxiliaryCustomerMemberships"]=90;counts["AuditLog"]=1000;counts["ProcessedFiles"]=368;counts["CanonicalStaffProfileRepair"]=1;
        var result=new DemoVerification([],counts);
        Assert.Equal(999,result.BusinessCount);Assert.True(result.Success);
        Assert.False(new DemoVerification(["unverified"],counts).Success);
    }

    [Theory]
    [InlineData("Pet:P001")]
    [InlineData("MediaAsset:PET-P001-01")]
    [InlineData("User:C001")]
    public void MissingPersistedOwnershipCannotBeHiddenByDeclaredTotals(string missing)
    {
        var plan=Plan();var owned=Owned(plan);Assert.True(owned.Remove(missing));
        Assert.Contains("OWNED_ID_MISSING:"+missing,DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned));
        Assert.Equal(999,plan.BusinessCount);
    }

    [Theory]
    [InlineData("Booking:invented")]
    [InlineData("RoomTypeAmenity:invented-guid")]
    [InlineData("User:ADMIN_CANONICAL")]
    public void UnplannedEntityClaimsCannotExpandTheApprovedCohort(string extra)
    {
        var plan=Plan();var owned=Owned(plan);owned.Add(extra,Guid.NewGuid());
        Assert.Contains("OWNED_ID_OUTSIDE_PLAN:"+extra,DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned));
    }

    [Theory]
    [InlineData("513e2312-6af2-4468-b2c4-3720bee54b0c")]
    [InlineData("171ca768-7ee7-4c41-b254-210d1b605561")]
    [InlineData("742901e7-33e5-4f74-86c4-8c2fba97880b")]
    [InlineData("ad6f2ec6-9f78-4b6c-a170-9d327a98bcc4")]
    public void CanonicalIdentityOrProfileCannotBeAdoptedAsNewDemoOwnership(string canonical)
    {
        var plan=Plan();var owned=Owned(plan);owned["User:C001"]=Guid.Parse(canonical);
        Assert.Contains("OWNED_ID_CANONICAL:User:C001",DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned));
    }

    [Fact]
    public void EmptyGeneratedKeyAndDuplicatePetKeysAreRejectedWithoutThrowing()
    {
        var plan=Plan();var owned=Owned(plan);owned["Room:D01-01"]=Guid.Empty;
        owned["Pet:P002"]=owned["Pet:P001"];
        var errors=DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned);
        Assert.Contains("OWNED_ID_EMPTY:Room:D01-01",errors);Assert.Contains(errors,error=>error.StartsWith("OWNED_ID_ALIAS:",StringComparison.Ordinal));
    }

    [Fact]
    public void PetPhotoMustShareItsOwnAssetKeyAndCannotAliasAnotherPetsAsset()
    {
        var plan=Plan();var owned=Owned(plan);owned["PetPhoto:PET-P001-01"]=owned["MediaAsset:PET-P002-01"];
        var errors=DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned);
        Assert.Contains("PET_PHOTO_ASSET_KEY:PET-P001-01",errors);Assert.Contains(errors,error=>error.StartsWith("OWNED_ID_ALIAS:",StringComparison.Ordinal));
        owned=Owned(plan);owned["PetPhoto:PET-P001-02"]=owned["PetPhoto:PET-P001-01"];
        Assert.Contains(DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned),error=>error.StartsWith("OWNED_ID_ALIAS:",StringComparison.Ordinal));
    }

    [Fact]
    public void PublicRoomPhotoDoesNotUseThePrivateSharedPrimaryKeyException()
    {
        var plan=Plan();var owned=Owned(plan);owned["RoomTypeMedia:ROOM-D01-01"]=owned["MediaAsset:ROOM-D01-01"];
        Assert.Contains(DevelopmentDemoDataVerifier.CheckOwnershipEnvelope(plan,owned),error=>error.StartsWith("OWNED_ID_ALIAS:",StringComparison.Ordinal));
    }

    [Fact]
    public async Task PendingAcquisitionAndUnfrozenDayReturnBeforeAnyDatabaseProviderIsRequired()
    {
        var plan=DevelopmentDemoDataManifest.FromJson(PendingPlan().ToJsonString());var owned=Owned(plan);
        await using var runtime=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        await using var historical=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        var result=await DevelopmentDemoDataVerifier.Verify(runtime,historical,plan,owned);
        Assert.False(result.Success);Assert.Equal(0,result.BusinessCount);Assert.Empty(result.Counts);
        Assert.Contains("EXECUTION_DAY_NOT_FROZEN",result.Errors);Assert.Contains(result.Errors,error=>error.StartsWith("ACQUISITION:",StringComparison.Ordinal));
    }

    [Fact]
    public async Task IncompleteOwnershipRemainsRejectedEvenWhenExecutionDayIsFrozen()
    {
        var node=JsonNode.Parse(Plan().Blueprint.GetRawText())!;node["D"]="2026-11-09";
        var plan=DevelopmentDemoDataManifest.FromJson(node.ToJsonString());
        await using var runtime=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        await using var historical=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().Options);
        var result=await DevelopmentDemoDataVerifier.Verify(runtime,historical,plan,new Dictionary<string,Guid>());
        Assert.Contains("OWNED_ID_MISSING:Pet:P001",result.Errors);Assert.DoesNotContain("EXECUTION_DAY_NOT_FROZEN",result.Errors);
        Assert.False(result.Success);Assert.Equal(0,result.BusinessCount);
    }

    [Fact]
    public void ApplyAdmissionRequiresExactRecordedGoAndAnExecutionDateInAdditionToRealMediaEvidence()
    {
        var node=PendingPlan();
        var pending=DevelopmentDemoDataRunner.Preflight(DevelopmentDemoDataManifest.FromJson(node.ToJsonString()),true);
        Assert.Contains("FROZEN_DAY_REQUIRED",pending);Assert.Contains("EXECUTION_GO_REQUIRED",pending);
        node["D"]="2026-11-09";
        var dayOnly=DevelopmentDemoDataRunner.Preflight(DevelopmentDemoDataManifest.FromJson(node.ToJsonString()),true);
        Assert.DoesNotContain("FROZEN_DAY_REQUIRED",dayOnly);Assert.Contains("EXECUTION_GO_REQUIRED",dayOnly);
        node["executionGo"]="GO-G01-DATA-01-R2";
        var recorded=DevelopmentDemoDataRunner.Preflight(DevelopmentDemoDataManifest.FromJson(node.ToJsonString()),true);
        Assert.DoesNotContain("FROZEN_DAY_REQUIRED",recorded);Assert.DoesNotContain("EXECUTION_GO_REQUIRED",recorded);
        Assert.NotEmpty(recorded); // The valid GO/date cannot manufacture missing photo provenance.
        Assert.Contains(recorded,error=>error.StartsWith("ACQUISITION_PENDING:",StringComparison.Ordinal));
    }

    [Fact]
    public async Task DryRunReturnsMissingMediaWithoutAuthorityConnectionsOrCreatingOutput()
    {
        var output=Path.Combine(Path.GetTempPath(),"G01-DEMO-READONLY-"+Guid.NewGuid().ToString("N"));
        Assert.False(Directory.Exists(output));
        var input=Path.Combine(Path.GetTempPath(),"G01-PENDING-MEDIA-"+Guid.NewGuid().ToString("N")+".json");
        await File.WriteAllTextAsync(input,PendingPlan().ToJsonString());
        try
        {
            var options=new DemoRunOptions(input,output,"not a database connection","not a setup connection","unused-room-root","unused-pet-root");
            await using var runner=new DevelopmentDemoDataRunner(options);
            var report=await runner.Run(DemoExecutionMode.DryRun);
            Assert.Equal("DRY_RUN",report.Phase);Assert.Equal(999,report.BusinessRecords);Assert.NotEmpty(report.Findings);
            Assert.Contains(report.Findings,e=>e.StartsWith("ACQUISITION_PENDING:",StringComparison.Ordinal));
            Assert.False(Directory.Exists(output));Assert.Null(runner.Provider);
        }
        finally {File.Delete(input);} // Only this test's generated input file; never source/SQL/media cleanup.
    }

    [Fact]
    public void CopyRefreshRemovesApprovedNameSuffixesAndPreservesClassificationIdempotently()
    {
        foreach(var item in new[]{
            (Field:"Name",Before:"Mầm Non · Minh họa",After:"Mầm Non"),
            (Field:"TierName",Before:"Giá tiêu chuẩn minh họa",After:"Giá tiêu chuẩn"),
            (Field:"Description",Before:"Không gian minh họa dành cho chó.",After:"Không gian tham khảo dành cho chó."),
            (Field:"Source",Before:"ILLUSTRATION",After:"ILLUSTRATION")})
        {
            var refreshed=DevelopmentDemoDataRunner.RefreshCopy(item.Before,item.Field);
            Assert.Equal(item.After,refreshed);
            Assert.Equal(item.After,DevelopmentDemoDataRunner.RefreshCopy(refreshed,item.Field));
        }
    }

    // Admission of declared metadata only: these invented fixture URLs are never fetched or imported.
    // Passing these cases does not certify the license or identity of a real photograph.
    private static JsonNode CommonsDeclaration()
    {
        var node=JsonNode.Parse(Plan().Blueprint.GetRawText())!;var slot=node["mediaSlots"]!.AsArray()[0]!;
        slot["AcquisitionStatus"]="SOURCE_VERIFIED_NOT_INGESTED";slot["Platform"]="Wikimedia Commons";
        slot["SourceImageId"]="declared-government-test-fixture";slot["SourceSha256"]=new string('a',64);
        slot["SourceUrl"]="https://commons.wikimedia.org/wiki/File:Declared_test_fixture.jpg";
        slot["DownloadUrl"]="https://upload.wikimedia.org/wikipedia/commons/a/ab/Declared_test_fixture.jpg";
        slot["License"]="Public domain (US federal government)";slot["LicenseUrl"]="https://commons.wikimedia.org/wiki/Template:PD-USGov";
        slot["FreeLicenseVerified"]=true;slot["PublicDomainBasisVerified"]=true;slot["GovernmentEmployeeWorkVerified"]=true;slot["CommonsCopyrightedFalse"]=true;
        slot["OriginalGovernmentSource"]="https://obamawhitehouse.archives.gov/";
        slot["Creator"]="Declared test photographer";slot["AccessDate"]="2026-11-09";
        slot["SourceEvidence"]="Synthetic metadata fixture only; no real photo or licensing evidence is certified by this test.";
        slot["Restrictions"]="No endorsement; test-only declaration, not an acquired image.";slot["EntityAssignmentVerified"]=true;
        slot["RawBytes"]=100;slot["RawWidth"]=10;slot["RawHeight"]=10;
        return node;
    }
    private static IReadOnlyList<string> FirstSlotAcquisitionErrors(JsonNode node)
    {
        var key=node["mediaSlots"]!.AsArray()[0]!["key"]!.GetValue<string>();
        return DevelopmentDemoDataManifest.FromJson(node.ToJsonString()).ValidateAcquisition().Where(x=>x.EndsWith(":"+key,StringComparison.Ordinal)).ToArray();
    }

    [Fact]
    public void DeclaredGovernmentCommonsMetadataAdmitsBothOfficialMediaHostsWithoutCertifyingRealImages()
    {
        foreach(var host in new[]{"upload.wikimedia.org","thumb.wikimedia.org"})
        foreach(var template in new[]{"PD-USGov","PD-USGov-White_House","PD-USGov-POTUS"})
        {
            var node=CommonsDeclaration();var slot=node["mediaSlots"]!.AsArray()[0]!;
            slot["DownloadUrl"]="https://"+host+"/wikipedia/commons/a/ab/Declared_test_fixture.jpg";
            slot["LicenseUrl"]="https://commons.wikimedia.org/wiki/Template:"+template;
            Assert.Empty(FirstSlotAcquisitionErrors(node));
        }
    }

    [Fact]
    public void CommonsRejectsOtherLicensesAndEachMissingGovernmentProvenanceDeclaration()
    {
        var node=CommonsDeclaration();node["mediaSlots"]!.AsArray()[0]!["License"]="CC BY-SA 4.0";
        Assert.Contains(FirstSlotAcquisitionErrors(node),x=>x.StartsWith("PUBLIC_DOMAIN_PROVENANCE:",StringComparison.Ordinal));
        foreach(var field in new[]{"FreeLicenseVerified","PublicDomainBasisVerified","GovernmentEmployeeWorkVerified","CommonsCopyrightedFalse"})
        {
            node=CommonsDeclaration();node["mediaSlots"]!.AsArray()[0]![field]=false;
            Assert.Contains(FirstSlotAcquisitionErrors(node),x=>x.StartsWith(field=="FreeLicenseVerified"?"LICENSE_EVIDENCE:":"PUBLIC_DOMAIN_PROVENANCE:",StringComparison.Ordinal));
        }
        node=CommonsDeclaration();node["mediaSlots"]!.AsArray()[0]!["OriginalGovernmentSource"]=null;
        Assert.Contains(FirstSlotAcquisitionErrors(node),x=>x.StartsWith("PUBLIC_DOMAIN_PROVENANCE:",StringComparison.Ordinal));
    }

    [Fact]
    public void CommonsRejectsUntrustedDownloadHostsAndWrongPathsForBothOfficialHosts()
    {
        foreach(var url in new[]{
            "https://upload.wikimedia.org.example.invalid/wikipedia/commons/a.jpg",
            "https://user@upload.wikimedia.org/wikipedia/commons/a.jpg",
            "https://upload.wikimedia.org/not-commons/a.jpg",
            "https://thumb.wikimedia.org/not-commons/a.jpg",
            "https://commons.wikimedia.org/wiki/File:Declared_test_fixture.jpg",
            "http://upload.wikimedia.org/wikipedia/commons/a.jpg"})
        {
            var node=CommonsDeclaration();node["mediaSlots"]!.AsArray()[0]!["DownloadUrl"]=url;
            Assert.Contains(FirstSlotAcquisitionErrors(node),x=>x.StartsWith("SOURCE_URLS:",StringComparison.Ordinal));
        }
    }

    [Fact]
    public void CommonsRequiresFileNamespaceAndTheOfficialHostForEitherGovernmentLicenseTemplate()
    {
        foreach(var url in new[]{"https://commons.wikimedia.org/wiki/Category:Dogs","https://example.invalid/wiki/File:Declared_test_fixture.jpg"})
        {
            var node=CommonsDeclaration();node["mediaSlots"]!.AsArray()[0]!["SourceUrl"]=url;
            Assert.Contains(FirstSlotAcquisitionErrors(node),x=>x.StartsWith("SOURCE_URLS:",StringComparison.Ordinal));
        }
        foreach(var url in new[]{"https://example.invalid/wiki/Template:PD-USGov","https://example.invalid/wiki/Template:PD-USGov-White_House","https://example.invalid/wiki/Template:PD-USGov-POTUS","https://commons.wikimedia.org/wiki/Template:CC-BY-SA-4.0"})
        {
            var node=CommonsDeclaration();node["mediaSlots"]!.AsArray()[0]!["LicenseUrl"]=url;
            Assert.Contains(FirstSlotAcquisitionErrors(node),x=>x.StartsWith("LICENSE_EVIDENCE:",StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task ByteVerificationReads184FullAndThumbnailPairsWithoutWriteOrDelete()
    {
        var (assets,store)=await StoredAssets();
        Assert.Empty(await DevelopmentDemoDataVerifier.VerifyStoredMedia(store,store,assets));
        Assert.Equal(368,store.Reads);Assert.Equal(184,store.ReadKeys.Distinct().Count());
    }

    [Fact]
    public async Task PublicRoomAndPrivatePetBytesAreReadOnlyFromTheirRespectiveExistingStores()
    {
        var (assets,petStore)=await StoredAssets();var roomStore=new ReadOnlyStore(petStore.Full);
        petStore.AllowedKeys=assets.Where(x=>x.StorageProvider=="LOCAL_PRIVATE_PET").Select(x=>x.StorageObjectKey).ToHashSet(StringComparer.Ordinal);
        roomStore.AllowedKeys=assets.Where(x=>x.StorageProvider=="LOCAL_ROOM_CATALOG").Select(x=>x.StorageObjectKey).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(await DevelopmentDemoDataVerifier.VerifyStoredMedia(petStore,roomStore,assets));
        Assert.Equal(328,petStore.Reads);Assert.Equal(40,roomStore.Reads);
    }

    [Fact]
    public async Task MissingThumbnailAndIncorrectProcessedChecksumFailIndependentOracles()
    {
        var (assets,store)=await StoredAssets();store.MissingThumbnail=assets[0].StorageObjectKey;assets[1].Sha256Checksum=new string('0',64);
        var errors=await DevelopmentDemoDataVerifier.VerifyStoredMedia(store,store,assets);
        Assert.Contains("STORED_MEDIA_MISSING_OR_INVALID:"+assets[0].Id,errors);
        Assert.Contains("STORED_MEDIA_PROCESSED_HASH:"+assets[1].Id,errors);
        Assert.DoesNotContain(errors,error=>assets.Any(asset=>error.Contains(asset.StorageObjectKey,StringComparison.Ordinal)));
    }

    [Fact]
    public async Task MatchingHashAndJpegMarkersDoNotCertifyUndecodableBytes()
    {
        var (assets,store)=await StoredAssets();store.Full=[0xff,0xd8,0xff,0xd9];
        foreach(var asset in assets){asset.SizeBytes=store.Full.Length;asset.Sha256Checksum=Convert.ToHexString(SHA256.HashData(store.Full));}
        var errors=await DevelopmentDemoDataVerifier.VerifyStoredMedia(store,store,assets);
        Assert.Equal(184,errors.Count(error=>error.StartsWith("STORED_MEDIA_MISSING_OR_INVALID:",StringComparison.Ordinal)));
        Assert.DoesNotContain(errors,error=>error.StartsWith("STORED_MEDIA_PROCESSED_HASH:",StringComparison.Ordinal));
    }

    [Fact]
    public async Task ForeignStorageProviderAndDuplicateAssetIdsCannotCertify368Files()
    {
        var (assets,store)=await StoredAssets();assets[1].Id=assets[0].Id;assets[0].StorageProvider="EXTERNAL_PUBLIC";
        var errors=await DevelopmentDemoDataVerifier.VerifyStoredMedia(store,store,assets);
        Assert.Contains("STORED_MEDIA_ASSET_TOTAL",errors);Assert.Contains("STORED_MEDIA_PROVIDER:"+assets[0].Id,errors);
    }

    private static Task<(MediaAsset[] Assets,ReadOnlyStore Store)> StoredAssets()
    {
        using var surface=SKSurface.Create(new SKImageInfo(2,2));surface.Canvas.Clear(SKColors.White);using var image=surface.Snapshot();using var encoded=image.Encode(SKEncodedImageFormat.Jpeg,80);
        var bytes=encoded.ToArray();var store=new ReadOnlyStore(bytes);
        var assets=Enumerable.Range(0,184).Select(i=>new MediaAsset{Id=Guid.NewGuid(),StorageObjectKey="synthetic-test-"+i,StorageProvider=i<20?"LOCAL_ROOM_CATALOG":"LOCAL_PRIVATE_PET",SizeBytes=bytes.Length,Sha256Checksum=Convert.ToHexString(SHA256.HashData(bytes))}).ToArray();
        return Task.FromResult((assets,store));
    }

    private sealed class ReadOnlyStore(byte[] bytes):IRoomCatalogMediaStore
    {
        public byte[] Full{get;set;}=bytes;public string? MissingThumbnail{get;set;}public HashSet<string>? AllowedKeys{get;set;}public int Reads{get;private set;}public List<string> ReadKeys{get;}=[];
        public Task<byte[]?> Read(string reference,bool thumbnail,CancellationToken ct){if(AllowedKeys is not null&&!AllowedKeys.Contains(reference))throw new InvalidOperationException("Cross-store read is forbidden.");Reads++;ReadKeys.Add(reference);return Task.FromResult(thumbnail&&reference==MissingThumbnail?null:(byte[]?)Full.ToArray());}
        public Task<string> Write(ProcessedPetPhoto photo,CancellationToken ct)=>throw new InvalidOperationException("The verifier must never write storage.");
        public Task Delete(string reference,CancellationToken ct)=>throw new InvalidOperationException("The verifier must never delete storage.");
    }
}

public sealed class DevelopmentDemoExecutionFactAttribute:FactAttribute
{
    public DevelopmentDemoExecutionFactAttribute()
    {
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("G01_DEMO_MODE")))
            Skip="NOT_RUN: explicit G01_DEMO_MODE and task-owned manifest/output are required; default tests never seed SQL.";
    }
}

// Explicit operator entry only. A passing DryRun is plan validation, never a seed or UAT PASS.
public sealed class DevelopmentDemoExecutionTests
{
    [DevelopmentDemoExecutionFact]
    [Trait("Category","DevelopmentDemoExecution")]
    public async Task ExplicitDevelopmentModeReportsActualPhaseWithoutClaimingBrowserOrHumanAcceptance()
    {
        string Required(string key)=>Environment.GetEnvironmentVariable(key) is {Length:>0} value?value:throw new InvalidOperationException("Required explicit execution setting: "+key);
        var modeText=Required("G01_DEMO_MODE");
        Assert.True(Enum.TryParse<DemoExecutionMode>(modeText,false,out var mode)&&Enum.IsDefined(mode)&&modeText==mode.ToString(),"G01_DEMO_MODE must be exactly DryRun, Apply, Verify or Retire.");
        var output=Path.GetFullPath(Required("G01_DEMO_OUTPUT")).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        Assert.StartsWith(@"D:\PetHotel\Dev\G01-UX-DATA-R2-20261109\",output,StringComparison.OrdinalIgnoreCase);
        if(mode!=DemoExecutionMode.DryRun)
        {
            Assert.Equal(Inventory.InventoryDevelopmentFixture.Revision2Go,Required("G01_DEV_SQL_GO"));
            Assert.Equal(Inventory.InventoryDevelopmentFixture.Revision2Governance,Required("G01_DEV_SQL_GOVERNANCE"));
        }
        var options=new DemoRunOptions(Required("G01_DEMO_MANIFEST"),output,
            mode==DemoExecutionMode.DryRun?"unused":Required("G01_DEV_SQL"),
            mode==DemoExecutionMode.DryRun?"unused":Required("G01_DEV_SQL_SETUP"),
            mode==DemoExecutionMode.DryRun?"unused":Required("G01_DEMO_ROOM_MEDIA_ROOT"),
            mode==DemoExecutionMode.DryRun?"unused":Required("G01_DEMO_PET_MEDIA_ROOT"));
        await using var runner=new DevelopmentDemoDataRunner(options);var result=await runner.Run(mode);
        Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output,"mode-"+mode+".json"),JsonSerializer.Serialize(new
        {
            Mode=mode.ToString(),result.Phase,result.BusinessRecords,result.Findings,
            PlannedOnly=mode==DemoExecutionMode.DryRun,
            BrowserAcceptance="NOT_RUN_BY_THIS_ENTRY",HumanAcceptance="NOT_SIGNED_BY_THIS_ENTRY"
        },new JsonSerializerOptions{WriteIndented=true}));
        if(mode==DemoExecutionMode.DryRun){Assert.Equal("DRY_RUN",result.Phase);Assert.Equal(999,result.BusinessRecords);return;}
        Assert.Empty(result.Findings);
        if(mode==DemoExecutionMode.Retire)Assert.Equal("RETIRED",result.Phase);
        else {Assert.Equal(999,result.BusinessRecords);Assert.Equal("SQL_VERIFIED_MEDIA_BROWSER_PENDING",result.Phase);}
    }
}
