using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PetHotel.Infrastructure.Application.Inventory;
using PetHotel.Infrastructure.Application.Pricing;

namespace PetHotel.Tests.Integration.DevelopmentData;

/// <summary>A read-only, non-secret data plan. Loading/validation never freezes a date, imports data or writes files.</summary>
public sealed class DevelopmentDemoDataManifest
{
    public static readonly IReadOnlyDictionary<string,int> ExpectedCounts=new System.Collections.ObjectModel.ReadOnlyDictionary<string,int>(new Dictionary<string,int>(StringComparer.Ordinal)
    {
        ["AspNetUsers"]=90,["CustomerProfile"]=90,["Pet"]=160,["EmergencyContact"]=110,["RoomType"]=10,["Room"]=40,
        ["Amenity"]=12,["RoomTypeAmenity"]=60,["RoomPricingTier"]=50,["SurchargeRule"]=5,["RoomMaintenanceBlock"]=4,
        ["RoomTypeMedia"]=20,["PetPhoto"]=164,["MediaAsset"]=184
    });
    public JsonElement Blueprint{get;}
    public string SourceSha256{get;}
    public string DatasetId=>Text(Blueprint,"datasetId")??"";
    public DateOnly? FrozenDay=>DateOnly.TryParseExact(Text(Blueprint,"D"),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var value)?value:null;
    public int BusinessCount=>ActualCounts().Values.Sum();
    public int PendingAcquisitionCount=>Rows("mediaSlots").Count(x=>Text(x,"AcquisitionStatus")=="TO_CURATE"||string.IsNullOrWhiteSpace(Text(x,"SourceImageId"))||string.IsNullOrWhiteSpace(Text(x,"SourceSha256")));

    private DevelopmentDemoDataManifest(byte[] bytes)
    {
        SourceSha256=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        ReadOnlyMemory<byte> json=bytes;if(bytes.AsSpan().StartsWith(new byte[]{0xef,0xbb,0xbf}))json=bytes.AsMemory(3);
        using var document=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=32});Blueprint=document.RootElement.Clone();
        if(Blueprint.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Manifest must be a JSON object.");
    }
    public static DevelopmentDemoDataManifest Load(string path)=>new(File.ReadAllBytes(path));
    public static DevelopmentDemoDataManifest FromJson(string json)=>new(Encoding.UTF8.GetBytes(json));
    public IReadOnlyList<JsonElement> Rows(string name)=>Property(Blueprint,name) is {ValueKind:JsonValueKind.Array} array?array.EnumerateArray().ToArray():[];

    public IReadOnlyDictionary<string,int> ActualCounts()
    {
        var media=Rows("mediaSlots");return new Dictionary<string,int>(StringComparer.Ordinal)
        {
            ["AspNetUsers"]=Rows("customers").Count,["CustomerProfile"]=Rows("customers").Count,["Pet"]=Rows("pets").Count,
            ["EmergencyContact"]=Rows("emergencyContacts").Count,["RoomType"]=Rows("roomTypes").Count,["Room"]=Rows("rooms").Count,
            ["Amenity"]=Rows("amenities").Count,["RoomTypeAmenity"]=Rows("roomTypeAmenities").Count,["RoomPricingTier"]=Rows("pricingTiers").Count,
            ["SurchargeRule"]=Rows("surchargeRules").Count,["RoomMaintenanceBlock"]=Rows("maintenanceBlocks").Count,
            ["RoomTypeMedia"]=media.Count(x=>Text(x,"Category")=="ROOM_TYPE_PUBLIC"),["PetPhoto"]=media.Count(x=>Text(x,"Category")=="PET_ALBUM"),["MediaAsset"]=media.Count
        };
    }

    public IReadOnlyList<string> ValidateStructure()
    {
        var errors=new List<string>();void Need(bool valid,string code){if(!valid)errors.Add(code);}
        Duplicates(Blueprint,"root",errors);
        Need(DatasetId=="DEMO-H01-V1","DATASET_ID");
        var actual=ActualCounts();foreach(var pair in ExpectedCounts){Need(actual[pair.Key]==pair.Value,"COUNT:"+pair.Key);Need(Number(Property(Blueprint,"counts"),pair.Key)==pair.Value,"DECLARED_COUNT:"+pair.Key);}
        Need(BusinessCount==999,"BUSINESS_TOTAL");
        foreach(var name in new[]{"customers","pets","emergencyContacts","roomTypes","rooms","amenities","pricingTiers","surchargeRules","maintenanceBlocks","mediaSlots"})Unique(Rows(name),"key",name,errors);
        foreach(var name in new[]{"bookings","stays","payments","healthRecords","careLogs"})Need(Rows(name).Count==0,"FUTURE_MODULE:"+name);
        var customers=Map(Rows("customers"));var owners=customers.Keys.Append("CUSTOMER_CANONICAL").ToHashSet(StringComparer.Ordinal);
        var pets=Rows("pets");var contacts=Rows("emergencyContacts");var contactMap=Map(contacts);
        Unique(Rows("customers"),"Email","EMAIL",errors,StringComparer.OrdinalIgnoreCase);
        foreach(var customer in customers.Values)
        {
            var key=Text(customer,"key")??"?";
            Need(Text(customer,"Role")=="CUSTOMER"&&Text(customer,"AccountStatus")=="ACTIVE","CUSTOMER_ROLE:"+key);
            Need(Text(customer,"Email")?.EndsWith(".invalid",StringComparison.OrdinalIgnoreCase)==true,"SYNTHETIC_EMAIL:"+key);
            Need(InventoryRules.Clean(Text(customer,"FullName"),120,true)&&Text(customer,"FullName")!.Contains("Demo",StringComparison.Ordinal),"CUSTOMER_NAME:"+key);
        }
        Unique(pets,"PetCode","PET_CODE",errors);
        Need(pets.Count(x=>Text(x,"Species")=="DOG")==96&&pets.Count(x=>Text(x,"Species")=="CAT")==64,"PET_SPECIES_DISTRIBUTION");
        Need(pets.Count(x=>Text(x,"owner")=="CUSTOMER_CANONICAL")==4,"CANONICAL_PET_APPEND");
        Need(contacts.Count(x=>Text(x,"owner")=="CUSTOMER_CANONICAL")==2,"CANONICAL_CONTACT_APPEND");
        var append=Property(Blueprint,"canonicalAppendScope");Need(Text(append,"owner")=="CUSTOMER_CANONICAL"&&Number(append,"NewPets")==4&&Number(append,"NewContacts")==2&&Text(append,"ExistingPetsContactsAvatars")=="PRESERVE","CANONICAL_APPEND_SCOPE");
        foreach(var pet in pets)
        {
            var key=Text(pet,"key")??"?";var owner=Text(pet,"owner")??"";var weight=Number(pet,"WeightKg");
            Need(owners.Contains(owner),"PET_OWNER:"+key);Need(weight is >0 and <=150&&InventoryRules.Decimal2(weight.Value),"PET_WEIGHT:"+key);
            Need(Text(pet,"Sex") is "MALE" or "FEMALE" or "UNKNOWN","PET_SEX:"+key);
            Need(Text(pet,"PetCode")=="DEMO-H01-"+key,"PET_NATURAL_CODE:"+key);
            Need(Number(pet,"AgeMonths") is >=0 and <=144&&Text(pet,"AgeRepresentation") is "EstimatedAgeMonths" or "BirthDateRelativeToD","PET_AGE:"+key);
            var preferred=Text(pet,"PreferredContactNaturalKey");if(preferred is not null)Need(contactMap.TryGetValue(preferred,out var contact)&&Text(contact,"owner")==owner,"CONTACT_OWNER:"+key);
        }
        foreach(var contact in contacts)
        {
            var key=Text(contact,"key")??"?";Need(owners.Contains(Text(contact,"owner")??""),"CONTACT_OWNER:"+key);
            Need(Regex.IsMatch(Text(contact,"PhoneNumber")??"",@"^\+120255501\d{2}$"),"SYNTHETIC_PHONE:"+key);
        }
        Need(customers.Keys.All(k=>pets.Any(p=>Text(p,"owner")==k)),"CUSTOMER_WITHOUT_PET");
        var types=Map(Rows("roomTypes"));var units=Rows("rooms");var unitMap=Map(units);var amenities=Map(Rows("amenities"));var links=Rows("roomTypeAmenities");
        Unique(types.Values,"Code","TYPE_CODE",errors,StringComparer.OrdinalIgnoreCase);Unique(types.Values,"Slug","TYPE_SLUG",errors,StringComparer.OrdinalIgnoreCase);Unique(units,"RoomCode","ROOM_CODE",errors,StringComparer.OrdinalIgnoreCase);
        foreach(var type in types.Values)
        {
            var key=Text(type,"key")??"?";Need(InventoryRules.Validate(TypeInput(type)).Count==0,"TYPE_FIELDS:"+key);
            Need(units.Count(x=>Text(x,"RoomType")==key)==4,"UNITS_PER_TYPE:"+key);
        }
        foreach(var room in units)
        {
            var key=Text(room,"key")??"?";var valid=types.TryGetValue(Text(room,"RoomType")??"",out var type);
            Need(valid,"ROOM_TYPE:"+key);if(valid)Need(Number(room,"SlotCapacity") is >=1 and <=10&&Number(room,"SlotCapacity")<=Number(type,"MaxSlotsPerRoom"),"ROOM_CAPACITY:"+key);
            Need(InventoryRules.Clean(Text(room,"FloorOrZone"),50,true),"ROOM_ZONE:"+key);Need(InventoryWorkspaceQueries.RoomStatus(Text(room,"FinalStatus"))&&Text(room,"FinalStatus") is not null,"ROOM_STATUS:"+key);
        }
        var zones=units.Where(x=>types.ContainsKey(Text(x,"RoomType")??"")).GroupBy(x=>InventoryRules.Zone(Text(x,"FloorOrZone")));
        foreach(var zone in zones)Need(zone.Select(x=>Text(types[Text(x,"RoomType")!],"TargetSpecies")).Distinct().Count()==1,"CROSS_SPECIES_ZONE");
        foreach(var amenity in amenities.Values)Need(InventoryRules.AmenityCategories.Contains(Text(amenity,"Category")),"AMENITY_CATEGORY:"+Text(amenity,"key"));
        Need(links.Select(x=>Text(x,"RoomType")+":"+Text(x,"Amenity")).Distinct().Count()==links.Count,"DUPLICATE_AMENITY_LINK");
        foreach(var link in links)Need(types.ContainsKey(Text(link,"RoomType")??"")&&amenities.ContainsKey(Text(link,"Amenity")??""),"AMENITY_LINK_FK");
        foreach(var type in types.Keys)Need(links.Count(x=>Text(x,"RoomType")==type)==6,"AMENITIES_PER_TYPE:"+type);

        var rateRows=new Dictionary<string,List<RateRow>>(StringComparer.Ordinal);
        foreach(var rate in Rows("pricingTiers"))
        {
            var key=Text(rate,"key")??"?";var typeKey=Text(rate,"RoomType")??"";var found=types.TryGetValue(typeKey,out var type);Need(found,"RATE_TYPE:"+key);if(!found)continue;
            var input=new RateInput(Text(rate,"TierName")??"",Number(rate,"MinWeightKg")??-1,Number(rate,"MaxWeightKg")??-1,Number(rate,"PricePerNightVnd")??-1,Number(rate,"AdditionalPetPricePerNightVnd"),Number(rate,"PricePerNightVnd")==0||Number(rate,"AdditionalPetPricePerNightVnd")==0,Text(rate,"ZeroReason"));
            Need(PricingRules.ValidRate(input,Number(type,"MinWeightKg")??-1,Number(type,"MaxWeightKg")??-1),"RATE_FIELDS:"+key);
            var start=OffsetDate(rate,"EffectiveFromOffsetDays",false);var end=OffsetDate(rate,"EffectiveToOffsetDays",true);
            Need(ValidOffset(rate,"EffectiveFromOffsetDays",true)&&ValidOffset(rate,"EffectiveToOffsetDays",false)&&start is not null&&(end is null||end>=start),"RATE_DATE:"+key);if(start is null)continue;
            var row=new RateRow(Guid.Empty,Guid.Empty,input.Name,input.Min,input.Max,input.Base,input.Shared,start.Value,end,true);
            if(!rateRows.TryGetValue(typeKey,out var list))rateRows[typeKey]=list=[];
            Need(!list.Any(x=>PricingRules.RatesOverlap(x,row)),"RATE_OVERLAP:"+key);list.Add(row);
        }
        Need(types.Values.Count(x=>Flag(x,"PublishAfterReadiness"))==9,"PUBLICATION_COUNT");
        Need(types.Values.Count(x=>Flag(x,"PublishAfterReadiness")&&!rateRows.ContainsKey(Text(x,"key")??""))==1,"INFORMATIONAL_NO_PRICE_COUNT");
        foreach(var type in types.Values.Where(x=>Flag(x,"PublishAfterReadiness")&&rateRows.ContainsKey(Text(x,"key")??"")))
        {
            var key=Text(type,"key")!;Need(rateRows[key].Count==6,"PUBLISHED_RATE_DISTRIBUTION:"+key);
            Need(!PricingRules.Coverage(Number(type,"MinWeightKg")??-1,Number(type,"MaxWeightKg")??-1,rateRows[key],FrozenDay??new DateOnly(2026,1,1)).Any(x=>x.Kind is "NO_RATE" or "AMBIGUOUS_RATE"),"PUBLISHED_RATE_COVERAGE:"+key);
        }
        var fees=new List<SurchargeInput>();foreach(var fee in Rows("surchargeRules"))
        {
            var key=Text(fee,"key")??"?";var row=new SurchargeInput(Text(fee,"Code")??"",Text(fee,"Name")??"",Text(fee,"Category")??"",Text(fee,"CalculationMethod")??"",Number(fee,"FlatAmountVnd"),Number(fee,"RatePercent"),OffsetDate(fee,"EffectiveFromOffsetDays",true),OffsetDate(fee,"EffectiveToOffsetDays",true),Clock(fee,"ApplicableStartTime"),Clock(fee,"ApplicableEndTime"),Text(fee,"Description"),true);
            Need(PricingRules.ValidSurcharge(row)&&ValidOffset(fee,"EffectiveFromOffsetDays",false)&&ValidOffset(fee,"EffectiveToOffsetDays",false),"SURCHARGE_FIELDS:"+key);Need(!fees.Any(x=>PricingRules.SurchargeOverlap(x,row)),"SURCHARGE_OVERLAP:"+key);fees.Add(row);
        }
        foreach(var block in Rows("maintenanceBlocks"))
        {
            var key=Text(block,"key")??"?";var found=unitMap.TryGetValue(Text(block,"Room")??"",out var room);Need(found,"BLOCK_ROOM:"+key);
            Need(ValidOffset(block,"StartOffsetDays",true)&&ValidOffset(block,"EndOffsetDays",true)&&Number(block,"EndOffsetDays")>Number(block,"StartOffsetDays"),"BLOCK_INTERVAL:"+key);
            Need(InventoryWorkspaceQueries.BlockStatus(Text(block,"FinalStatus"))&&Text(block,"FinalStatus") is not null,"BLOCK_STATUS:"+key);
            if(found&&Text(block,"FinalStatus")=="IN_PROGRESS")Need(Text(room,"FinalStatus")=="MAINTENANCE","BLOCK_ROOM_STATE:"+key);
            if(found&&Text(block,"FinalStatus")=="COMPLETED")Need(Text(room,"FinalStatus")=="CLEANING","BLOCK_ROOM_STATE:"+key);
        }
        var media=Rows("mediaSlots");var petKeys=Map(pets);
        foreach(var slot in media)
        {
            var key=Text(slot,"key")??"?";var entity=Text(slot,"Entity")??"";var category=Text(slot,"Category");
            if(category=="ROOM_TYPE_PUBLIC")Need(types.ContainsKey(entity)&&Text(slot,"Visibility")=="PUBLIC"&&Text(slot,"Classification")=="ILLUSTRATION","ROOM_MEDIA_SCOPE:"+key);
            else Need(category=="PET_ALBUM"&&petKeys.ContainsKey(entity)&&Text(slot,"Visibility")=="OWNER_AND_STAFF"&&Text(slot,"Classification")=="DEMO","PET_MEDIA_SCOPE:"+key);
        }
        foreach(var type in types.Keys)Need(media.Count(x=>Text(x,"Entity")==type&&Text(x,"Category")=="ROOM_TYPE_PUBLIC"&&Flag(x,"IsPrimary"))==1,"PRIMARY_PHOTO:"+type);
        var portraits=media.Where(x=>Text(x,"Category")=="PET_ALBUM"&&Flag(x,"SetAvatar")).ToArray();Need(portraits.Length==144&&portraits.Select(x=>Text(x,"Entity")).Distinct().Count()==144,"PORTRAIT_ASSIGNMENT");
        Need(petKeys.Keys.Count(k=>!media.Any(x=>Text(x,"Category")=="PET_ALBUM"&&Text(x,"Entity")==k))==16,"EMPTY_PET_MEDIA_COUNT");
        Need(media.Count(x=>Text(x,"Category")=="PET_ALBUM"&&Text(x,"Entity")=="P001")==10,"P001_ALBUM_PAGING");
        return errors;
    }

    /// <summary>Checks declared acquisition evidence completeness. It cannot certify licenses, inspect animals or prove local bytes/HTTP ingestion.</summary>
    public IReadOnlyList<string> ValidateAcquisition()
    {
        var errors=new List<string>();var ids=new HashSet<string>(StringComparer.Ordinal);var hashes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var slot in Rows("mediaSlots"))
        {
            var key=Text(slot,"key")??"?";void Need(bool ok,string code){if(!ok)errors.Add(code+":"+key);}
            Need(Text(slot,"AcquisitionStatus") is "PILOT_VERIFIED_NOT_INGESTED" or "SOURCE_VERIFIED_NOT_INGESTED" or "READY_FOR_INGEST" or "INGESTED","ACQUISITION_PENDING");
            var platform=Text(slot,"Platform");var source=Text(slot,"SourceImageId");var hash=Text(slot,"SourceSha256");
            Need(platform is "Pexels" or "Unsplash" or "Wikimedia Commons","SOURCE_PLATFORM");Need(!string.IsNullOrWhiteSpace(source),"SOURCE_ID");if(!string.IsNullOrWhiteSpace(source))Need(ids.Add(platform+":"+source),"DUPLICATE_SOURCE_ID");
            Need(hash is not null&&Regex.IsMatch(hash,@"^[0-9a-fA-F]{64}$"),"RAW_SHA256");if(hash is not null)Need(hashes.Add(hash),"DUPLICATE_SOURCE_SHA256");
            Need(SourceLocation(platform,Text(slot,"SourceUrl"),false)&&SourceLocation(platform,Text(slot,"DownloadUrl"),true),"SOURCE_URLS");
            Need(LicenseLocation(platform,Text(slot,"LicenseUrl"))&&!string.IsNullOrWhiteSpace(Text(slot,"License"))&&Flag(slot,"FreeLicenseVerified"),"LICENSE_EVIDENCE");
            if(platform=="Wikimedia Commons")Need(Text(slot,"License")=="Public domain (US federal government)"&&Flag(slot,"PublicDomainBasisVerified")&&Flag(slot,"GovernmentEmployeeWorkVerified")&&Flag(slot,"CommonsCopyrightedFalse")&&!string.IsNullOrWhiteSpace(Text(slot,"OriginalGovernmentSource")),"PUBLIC_DOMAIN_PROVENANCE");
            Need(DateOnly.TryParseExact(Text(slot,"AccessDate"),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)&&!string.IsNullOrWhiteSpace(Text(slot,"Creator"))&&!string.IsNullOrWhiteSpace(Text(slot,"SourceEvidence")),"SOURCE_PROVENANCE");
            Need(Flag(slot,"EntityAssignmentVerified")&&!string.IsNullOrWhiteSpace(Text(slot,"Restrictions")),"ENTITY_ASSIGNMENT_REVIEW");
            var width=Number(slot,"RawWidth");var height=Number(slot,"RawHeight");Need(Number(slot,"RawBytes") is >0 and <=2097152&&width is >0 and <=4096&&height is >0 and <=4096&&width*height<=4*1024*1024,"SOURCE_BYTE_BOUNDS");
        }
        foreach(var series in Rows("mediaSlots").Where(x=>Text(x,"Category")=="PET_ALBUM").GroupBy(x=>Text(x,"Entity")))
            if(series.Count()>1&&(series.Any(x=>!Flag(x,"SameIndividualSeriesVerified")||string.IsNullOrWhiteSpace(Text(x,"SameIndividualSeriesId")))||series.Select(x=>Text(x,"SameIndividualSeriesId")).Distinct().Count()!=1))errors.Add("SAME_INDIVIDUAL_SERIES:"+series.Key);
        return errors;
    }

    private DateOnly? OffsetDate(JsonElement row,string property,bool nullable)
    {
        var value=Number(row,property);if(value is null)return null;if(value<0||value!=decimal.Truncate(value.Value)||value>int.MaxValue)return null;
        var day=FrozenDay??new DateOnly(2026,1,1);var ordinal=(long)day.DayNumber+(int)value.Value;return ordinal>DateOnly.MaxValue.DayNumber?null:DateOnly.FromDayNumber((int)ordinal);
    }
    private bool ValidOffset(JsonElement row,string property,bool required)=>Property(row,property).ValueKind is JsonValueKind.Null or JsonValueKind.Undefined?!required:OffsetDate(row,property,false) is not null;
    private static TypeInput TypeInput(JsonElement x)=>new(Text(x,"Code")??"",Text(x,"Name")??"",Text(x,"Slug")??"",Text(x,"ShortSummary")??"",Text(x,"Description")??"",Text(x,"TargetSpecies")??"",Number(x,"MinWeightKg")??-1,Number(x,"MaxWeightKg")??-1,Number(x,"MaxCombinedWeightKg"),Integer(x,"MaxHeightCm"),Number(x,"AreaSqm")??-1,Integer(x,"LengthCm"),Integer(x,"WidthCm"),Integer(x,"HeightCm"),Integer(x,"MaxSlotsPerRoom")??0,Text(x,"SuitabilityNote"),0);
    private static bool Https(string? value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme==Uri.UriSchemeHttps&&!string.IsNullOrEmpty(uri.Host)&&string.IsNullOrEmpty(uri.UserInfo);
    private static bool SourceLocation(string? platform,string? value,bool download)
    {
        if(!Https(value))return false;var uri=new Uri(value!);
        return platform switch
        {
            "Pexels"=>download?uri.Host=="images.pexels.com":uri.Host is "www.pexels.com" or "pexels.com"&&uri.AbsolutePath.StartsWith("/photo/",StringComparison.Ordinal),
            "Unsplash"=>download?uri.Host=="images.unsplash.com":uri.Host is "www.unsplash.com" or "unsplash.com"&&uri.AbsolutePath.StartsWith("/photos/",StringComparison.Ordinal),
            "Wikimedia Commons"=>download?uri.Host is "upload.wikimedia.org" or "thumb.wikimedia.org"&&uri.AbsolutePath.StartsWith("/wikipedia/commons/",StringComparison.Ordinal):uri.Host=="commons.wikimedia.org"&&Uri.UnescapeDataString(uri.AbsolutePath).StartsWith("/wiki/File:",StringComparison.Ordinal),
            _=>false
        };
    }
    private static bool LicenseLocation(string? platform,string? value)
    {
        if(!Https(value))return false;var uri=new Uri(value!);
        if(platform=="Wikimedia Commons")return uri.Host=="commons.wikimedia.org"&&Uri.UnescapeDataString(uri.AbsolutePath).TrimEnd('/') is "/wiki/Template:PD-USGov" or "/wiki/Template:PD-USGov-White_House" or "/wiki/Template:PD-USGov-POTUS";
        return uri.AbsolutePath.TrimEnd('/')=="/license"&&(platform=="Pexels"&&uri.Host is "www.pexels.com" or "pexels.com"||platform=="Unsplash"&&uri.Host is "www.unsplash.com" or "unsplash.com");
    }
    private static TimeOnly? Clock(JsonElement x,string property)=>TimeOnly.TryParseExact(Text(x,property),["HH:mm","HH:mm:ss"],CultureInfo.InvariantCulture,DateTimeStyles.None,out var t)?t:null;
    private static int? Integer(JsonElement x,string property)=>Property(x,property) is {ValueKind:JsonValueKind.Number} p&&p.TryGetInt32(out var n)?n:null;
    private static JsonElement Property(JsonElement x,string name)=>x.ValueKind==JsonValueKind.Object&&x.TryGetProperty(name,out var value)?value:default;
    private static string? Text(JsonElement x,string name)=>Property(x,name) is {ValueKind:JsonValueKind.String} value?value.GetString():null;
    private static decimal? Number(JsonElement x,string name)=>Property(x,name) is {ValueKind:JsonValueKind.Number} value&&value.TryGetDecimal(out var n)?n:null;
    private static bool Flag(JsonElement x,string name)=>Property(x,name).ValueKind==JsonValueKind.True;
    private static Dictionary<string,JsonElement> Map(IEnumerable<JsonElement> rows)=>rows.GroupBy(x=>Text(x,"key")??"",StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.Ordinal);
    private static void Unique(IEnumerable<JsonElement> rows,string property,string kind,List<string> errors,StringComparer? comparer=null)
    {var set=new HashSet<string>(comparer??StringComparer.Ordinal);foreach(var row in rows){var key=Text(row,property);if(string.IsNullOrWhiteSpace(key))errors.Add("MISSING_KEY:"+kind);else if(!set.Add(key))errors.Add("DUPLICATE_KEY:"+kind);}}
    private static void Duplicates(JsonElement node,string path,List<string> errors)
    {
        if(node.ValueKind==JsonValueKind.Object){var keys=new HashSet<string>(StringComparer.Ordinal);foreach(var p in node.EnumerateObject()){if(!keys.Add(p.Name))errors.Add("DUPLICATE_JSON_PROPERTY:"+path);Duplicates(p.Value,path+"."+p.Name,errors);}}
        else if(node.ValueKind==JsonValueKind.Array)foreach(var value in node.EnumerateArray())Duplicates(value,path+"[]",errors);
    }
}
