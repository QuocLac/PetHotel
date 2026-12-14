using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace PetHotel.Tests.Integration.DevelopmentData;

// Pure plan validation. These tests do not certify real image acquisition, SQL APPLY, delegation or UAT.
public sealed class DevelopmentDemoManifestTests
{
    private static string BlueprintPath([CallerFilePath]string source="")
    {
        var direct=Path.Combine(Path.GetDirectoryName(source)!,"demo-h01-v1.json");if(File.Exists(direct))return direct;
        foreach(var root in new[]{Directory.GetCurrentDirectory(),AppContext.BaseDirectory})
        {
            var dir=new DirectoryInfo(root);for(var n=0;dir is not null&&n<10;n++,dir=dir.Parent)
            {var candidate=Path.Combine(dir.FullName,"tests","PetHotel.Tests.Integration","DevelopmentData","demo-h01-v1.json");if(File.Exists(candidate))return candidate;}
        }
        throw new FileNotFoundException("The reviewed source blueprint is required for pure validation.");
    }
    private static JsonNode Plan()=>JsonNode.Parse(File.ReadAllText(BlueprintPath()))!;
    private static DevelopmentDemoDataManifest Manifest(JsonNode plan)=>DevelopmentDemoDataManifest.FromJson(plan.ToJsonString());
    private static void Has(IReadOnlyList<string> errors,string code)=>Assert.Contains(errors,e=>e.StartsWith(code,StringComparison.Ordinal));
    // Negative metadata fixtures are independent of whether the reviewed source is pending or fully curated.
    // They are never written back to that source or used as actual license/acquisition evidence.
    private static JsonNode UncuratedPlan()
    {
        var node=Plan();
        foreach(var slot in node["mediaSlots"]!.AsArray())
        {
            slot!["AcquisitionStatus"]="TO_CURATE";
            foreach(var field in new[]{"SourceImageId","SourceSha256","Platform","SourceUrl","DownloadUrl","License","LicenseUrl","Creator","AccessDate","SourceEvidence","OriginalGovernmentSource","SameIndividualSeriesId"})slot[field]=null;
            foreach(var field in new[]{"FreeLicenseVerified","EntityAssignmentVerified","SameIndividualSeriesVerified","PublicDomainBasisVerified","GovernmentEmployeeWorkVerified","CommonsCopyrightedFalse"})slot[field]=false;
        }
        return node;
    }
    private static void DeclareTestPilot(JsonNode slot,int number)
    {
        slot["AcquisitionStatus"]="PILOT_VERIFIED_NOT_INGESTED";slot["Platform"]="Pexels";
        slot["SourceImageId"]="declared-negative-fixture-"+number;
        slot["SourceSha256"]=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("declared-negative-fixture-"+number)));
        slot["SourceUrl"]="https://www.pexels.com/photo/declared-test-fixture-"+number+"/";
        slot["DownloadUrl"]="https://images.pexels.com/photos/"+number+"/declared-test-fixture.jpeg";
        slot["License"]="Declared Pexels license test fixture";slot["LicenseUrl"]="https://www.pexels.com/license/";
        slot["Creator"]="Declared test creator";slot["AccessDate"]="2026-11-09";
        slot["SourceEvidence"]="Synthetic negative-test metadata only; no real image or license is certified.";
        slot["Restrictions"]="Test-only declaration; not acquired or imported.";
        slot["FreeLicenseVerified"]=true;slot["EntityAssignmentVerified"]=true;slot["RawBytes"]=100;slot["RawWidth"]=10;slot["RawHeight"]=10;
    }

    [Fact]
    public void ReviewedBlueprintHasExactly999BusinessRowsWithConsistentOwnersAndUnfrozenDay()
    {
        var manifest=DevelopmentDemoDataManifest.Load(BlueprintPath());Assert.Equal("DEMO-H01-V1",manifest.DatasetId);Assert.Equal(999,manifest.BusinessCount);Assert.Null(manifest.FrozenDay);Assert.Empty(manifest.ValidateStructure());
        Assert.Equal(90,manifest.Rows("customers").Count);Assert.Equal(160,manifest.Rows("pets").Count);Assert.Equal(184,manifest.Rows("mediaSlots").Count);
    }

    [Fact]
    public void LoadHashesExactSourceBytesWithoutFreezingOrRewritingThePlan()
    {
        var path=BlueprintPath();var before=File.ReadAllBytes(path);var time=File.GetLastWriteTimeUtc(path);var first=DevelopmentDemoDataManifest.Load(path);var second=DevelopmentDemoDataManifest.Load(path);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(before)).ToLowerInvariant(),first.SourceSha256);Assert.Equal(first.SourceSha256,second.SourceSha256);Assert.Equal(before,File.ReadAllBytes(path));Assert.Equal(time,File.GetLastWriteTimeUtc(path));Assert.Null(first.FrozenDay);
        var node=Plan();node["D"]="2026-11-09";var frozen=Manifest(node);Assert.Equal(new DateOnly(2026,11,9),frozen.FrozenDay);Assert.Empty(frozen.ValidateStructure());Assert.NotEqual(first.SourceSha256,frozen.SourceSha256);
    }

    [Fact]
    public void DeclaredTotalsCannotHideMissingRowsOrCountMembershipsAsBusinessData()
    {
        var node=Plan();node["counts"]!["MediaAsset"]=999;var manifest=Manifest(node);Assert.Equal(999,manifest.BusinessCount);Has(manifest.ValidateStructure(),"DECLARED_COUNT:MediaAsset");
        node=Plan();node["pets"]!.AsArray().RemoveAt(159);manifest=Manifest(node);Assert.Equal(998,manifest.BusinessCount);Has(manifest.ValidateStructure(),"COUNT:Pet");Has(manifest.ValidateStructure(),"BUSINESS_TOTAL");
    }

    [Fact]
    public void NaturalKeyAndNormalizedEmailCollisionsAreRejected()
    {
        var node=Plan();node["customers"]![1]!["Email"]=node["customers"]![0]!["Email"]!.GetValue<string>().ToUpperInvariant();node["pets"]![1]!["PetCode"]=node["pets"]![0]!["PetCode"]!.GetValue<string>();node["roomTypes"]![1]!["key"]=node["roomTypes"]![0]!["key"]!.GetValue<string>();var errors=Manifest(node).ValidateStructure();Has(errors,"DUPLICATE_KEY:EMAIL");Has(errors,"DUPLICATE_KEY:PET_CODE");Has(errors,"DUPLICATE_KEY:roomTypes");
    }

    [Fact]
    public void OwnerContactAndCanonicalAppendScopesAreValidatedWithoutAdoptingForeignRows()
    {
        var node=Plan();node["pets"]![5]!["owner"]="FOREIGN_OWNER";node["pets"]![0]!["PreferredContactNaturalKey"]=node["emergencyContacts"]![5]!["key"]!.GetValue<string>();node["canonicalAppendScope"]!["NewPets"]=5;
        var errors=Manifest(node).ValidateStructure();Has(errors,"PET_OWNER:");Has(errors,"CONTACT_OWNER:P001");Has(errors,"CANONICAL_APPEND_SCOPE");
    }

    [Fact]
    public void PrivilegedSyntheticRolesRealContactNumbersAndFutureModulesAreRejected()
    {
        var node=Plan();node["customers"]![0]!["Role"]="ADMIN";node["customers"]![0]!["Email"]="synthetic@example.com";node["emergencyContacts"]![0]!["PhoneNumber"]="0900000000";node["bookings"]=new JsonArray(new JsonObject{["key"]="UNAPPROVED"});
        var errors=Manifest(node).ValidateStructure();Has(errors,"CUSTOMER_ROLE:");Has(errors,"SYNTHETIC_EMAIL:");Has(errors,"SYNTHETIC_PHONE:");Has(errors,"FUTURE_MODULE:bookings");
    }

    [Fact]
    public void UnitCapacityCrossSpeciesZonesAndMissingAmenityLinksAreRejected()
    {
        var node=Plan();node["rooms"]![0]!["SlotCapacity"]=10;var catRoom=node["rooms"]!.AsArray().First(x=>x!["RoomType"]!.GetValue<string>().StartsWith("C",StringComparison.Ordinal))!;catRoom["FloorOrZone"]=node["rooms"]![0]!["FloorOrZone"]!.GetValue<string>();node["roomTypeAmenities"]![0]!["Amenity"]="FOREIGN_AMENITY";
        var errors=Manifest(node).ValidateStructure();Has(errors,"ROOM_CAPACITY:");Has(errors,"CROSS_SPECIES_ZONE");Has(errors,"AMENITY_LINK_FK");
    }

    [Fact]
    public void TariffsRejectFractionalMoneyOverlapsGapsAndDateOverflow()
    {
        var fractional=Plan();fractional["pricingTiers"]![0]!["PricePerNightVnd"]=180000.5m;Has(Manifest(fractional).ValidateStructure(),"RATE_FIELDS:");
        var overlap=Plan();overlap["pricingTiers"]![1]!["MinWeightKg"]=0;Has(Manifest(overlap).ValidateStructure(),"RATE_OVERLAP:");
        var gap=Plan();gap["pricingTiers"]![0]!["MaxWeightKg"]=1;Has(Manifest(gap).ValidateStructure(),"PUBLISHED_RATE_COVERAGE:");
        var overflow=Plan();overflow["D"]="9999-12-31";Has(Manifest(overflow).ValidateStructure(),"RATE_DATE:");
    }

    [Fact]
    public void SharedNullAndExplicitZeroRemainDifferentWhileAlbumAvatarReusesExistingSlots()
    {
        var manifest=DevelopmentDemoDataManifest.Load(BlueprintPath());var rates=manifest.Rows("pricingTiers");Assert.Contains(rates,r=>r.GetProperty("AdditionalPetPricePerNightVnd").ValueKind==System.Text.Json.JsonValueKind.Null);Assert.Contains(rates,r=>r.GetProperty("AdditionalPetPricePerNightVnd").ValueKind==System.Text.Json.JsonValueKind.Number&&r.GetProperty("AdditionalPetPricePerNightVnd").GetDecimal()==0);
        Assert.Equal(144,manifest.Rows("mediaSlots").Count(r=>r.TryGetProperty("SetAvatar",out var value)&&value.ValueKind==System.Text.Json.JsonValueKind.True));Assert.Equal(184,manifest.ActualCounts()["MediaAsset"]);Assert.Empty(manifest.ValidateStructure());
    }

    [Fact]
    public void PrivatePetPhotosCannotBecomePublicOrDuplicatePortraitPointers()
    {
        var node=Plan();var pets=node["mediaSlots"]!.AsArray().Where(x=>x!["Category"]!.GetValue<string>()=="PET_ALBUM").ToArray();pets[0]!["Visibility"]="PUBLIC";pets[1]!["Entity"]="P001";var errors=Manifest(node).ValidateStructure();Has(errors,"PET_MEDIA_SCOPE:");Has(errors,"PORTRAIT_ASSIGNMENT");
    }

    [Fact]
    public void FourDeclaredPilotsDoNotMarkTheOther180SlotsOrAnimalSeriesReady()
    {
        var node=UncuratedPlan();var firstFour=node["mediaSlots"]!.AsArray().Take(4).ToArray();for(var i=0;i<firstFour.Length;i++)DeclareTestPilot(firstFour[i]!,i+1);
        var manifest=Manifest(node);Assert.Equal(180,manifest.PendingAcquisitionCount);Assert.Equal(4,manifest.Rows("mediaSlots").Count(x=>x.GetProperty("AcquisitionStatus").GetString()=="PILOT_VERIFIED_NOT_INGESTED"));
        var errors=manifest.ValidateAcquisition();Has(errors,"ACQUISITION_PENDING:");Has(errors,"SAME_INDIVIDUAL_SERIES:P001");Assert.NotEmpty(errors);
    }

    [Fact]
    public void AcquisitionRejectsDuplicateSourceBytesMissingLicenseAndUnreviewedAssignment()
    {
        var node=UncuratedPlan();var pilots=node["mediaSlots"]!.AsArray().Take(2).ToArray();DeclareTestPilot(pilots[0]!,1);DeclareTestPilot(pilots[1]!,2);
        var clean=Manifest(node).ValidateAcquisition();Assert.DoesNotContain(clean,e=>e.StartsWith("DUPLICATE_SOURCE_ID:",StringComparison.Ordinal)||e.StartsWith("DUPLICATE_SOURCE_SHA256:",StringComparison.Ordinal));
        pilots[1]!["SourceImageId"]=pilots[0]!["SourceImageId"]!.GetValue<string>();pilots[1]!["SourceSha256"]=pilots[0]!["SourceSha256"]!.GetValue<string>();pilots[0]!["FreeLicenseVerified"]=false;pilots[0]!["EntityAssignmentVerified"]=false;
        var errors=Manifest(node).ValidateAcquisition();Has(errors,"DUPLICATE_SOURCE_ID:");Has(errors,"DUPLICATE_SOURCE_SHA256:");Has(errors,"LICENSE_EVIDENCE:");Has(errors,"ENTITY_ASSIGNMENT_REVIEW:");
    }

    [Fact]
    public void AcquisitionSourceAndLicenseUrlsMustMatchTheDeclaredFreePlatform()
    {
        var node=UncuratedPlan();var pilot=node["mediaSlots"]!.AsArray()[0]!;DeclareTestPilot(pilot,1);var key=pilot["key"]!.GetValue<string>();
        var clean=Manifest(node).ValidateAcquisition();Assert.DoesNotContain("SOURCE_URLS:"+key,clean);Assert.DoesNotContain("LICENSE_EVIDENCE:"+key,clean);
        pilot["SourceUrl"]="https://example.invalid/unverified";pilot["LicenseUrl"]="https://example.invalid/license";var errors=Manifest(node).ValidateAcquisition();Assert.Contains("SOURCE_URLS:"+key,errors);Assert.Contains("LICENSE_EVIDENCE:"+key,errors);
    }

    [Fact]
    public void DuplicateJsonPropertiesAreNotSilentlyAcceptedAsAnApprovedManifest()
    {
        var original=Plan().ToJsonString();var duplicate=original.Insert(1,"\"datasetId\":\"DEMO-H01-V1\",");Assert.NotEqual(original,duplicate);Has(DevelopmentDemoDataManifest.FromJson(duplicate).ValidateStructure(),"DUPLICATE_JSON_PROPERTY:");
        Assert.Throws<InvalidDataException>(()=>DevelopmentDemoDataManifest.FromJson("[]"));
    }
}
