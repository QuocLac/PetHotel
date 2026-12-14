using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Catalog;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Pricing;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using SkiaSharp;

namespace PetHotel.Tests.Integration.DevelopmentData;

public sealed record DemoVerification(IReadOnlyList<string> Errors, IReadOnlyDictionary<string, int> Counts)
{
    public bool Success => Errors.Count == 0;
    // Memberships, audit, profile repair and physical files never inflate the business target.
    public int BusinessCount => DevelopmentDemoDataManifest.ExpectedCounts.Keys.Sum(k => Counts.GetValueOrDefault(k));
}

/// <summary>Read-only post-import oracle. Caller retains the original canonical/legacy fingerprints separately.</summary>
public static class DevelopmentDemoDataVerifier
{
    public static readonly Guid CanonicalAdmin = Guid.Parse("513e2312-6af2-4468-b2c4-3720bee54b0c");
    public static readonly Guid CanonicalStaff = Guid.Parse("171ca768-7ee7-4c41-b254-210d1b605561");
    public static readonly Guid CanonicalCustomer = Guid.Parse("742901e7-33e5-4f74-86c4-8c2fba97880b");
    public static readonly Guid CanonicalCustomerProfile = Guid.Parse("ad6f2ec6-9f78-4b6c-a170-9d327a98bcc4");
    private static readonly Guid[] ProtectedIds = [CanonicalAdmin, CanonicalStaff, CanonicalCustomer, CanonicalCustomerProfile];
    private static readonly (string Rows, string Kind)[] SingleKeyRows =
    [
        ("customers", "User"), ("customers", "CustomerProfile"), ("pets", "Pet"),
        ("emergencyContacts", "EmergencyContact"), ("roomTypes", "RoomType"), ("rooms", "Room"),
        ("amenities", "Amenity"), ("pricingTiers", "RoomPricingTier"), ("surchargeRules", "SurchargeRule"),
        ("maintenanceBlocks", "RoomMaintenanceBlock")
    ];

    public static IReadOnlyList<string> ExpectedOwnershipKeys(DevelopmentDemoDataManifest manifest)
    {
        var keys = SingleKeyRows.SelectMany(pair => manifest.Rows(pair.Rows).Select(row => pair.Kind + ":" + S(row, "key"))).ToList();
        foreach (var slot in manifest.Rows("mediaSlots"))
        {
            keys.Add("MediaAsset:" + S(slot, "key"));
            keys.Add((S(slot, "Category") == "ROOM_TYPE_PUBLIC" ? "RoomTypeMedia:" : "PetPhoto:") + S(slot, "key"));
        }
        return keys;
    }

    public static IReadOnlyList<string> CheckOwnershipEnvelope(DevelopmentDemoDataManifest manifest, IReadOnlyDictionary<string, Guid> ownedIds)
    {
        var errors = manifest.ValidateStructure().Select(x => "PLAN_STRUCTURE:" + x).ToList();
        var expected = ExpectedOwnershipKeys(manifest).ToHashSet(StringComparer.Ordinal);
        foreach (var key in expected.Where(k => !ownedIds.ContainsKey(k))) errors.Add("OWNED_ID_MISSING:" + key);
        foreach (var pair in ownedIds)
        {
            if (!expected.Contains(pair.Key)) errors.Add("OWNED_ID_OUTSIDE_PLAN:" + pair.Key);
            if (pair.Value == Guid.Empty) errors.Add("OWNED_ID_EMPTY:" + pair.Key);
            if (ProtectedIds.Contains(pair.Value)) errors.Add("OWNED_ID_CANONICAL:" + pair.Key);
        }
        foreach (var group in ownedIds.Where(x => x.Value != Guid.Empty).GroupBy(x => x.Value).Where(x => x.Count() > 1))
        {
            var keys = group.Select(x => x.Key).ToArray();
            var pet = keys.Where(x => x.StartsWith("PetPhoto:", StringComparison.Ordinal)).ToArray();
            if (keys.Length != 2 || pet.Length != 1 || !keys.Contains("MediaAsset:" + pet[0][9..], StringComparer.Ordinal))
                errors.Add("OWNED_ID_ALIAS:" + string.Join("|", keys.Order(StringComparer.Ordinal)));
        }
        foreach (var slot in manifest.Rows("mediaSlots").Where(x => S(x, "Category") == "PET_ALBUM"))
        {
            var key = S(slot, "key");
            if (ownedIds.TryGetValue("PetPhoto:" + key, out var photo) && ownedIds.TryGetValue("MediaAsset:" + key, out var asset) && photo != asset)
                errors.Add("PET_PHOTO_ASSET_KEY:" + key);
        }
        return errors;
    }

    public static async Task<DemoVerification> Verify(AppDbContext runtime, AppDbContext historicalRead,
        DevelopmentDemoDataManifest manifest, IReadOnlyDictionary<string, Guid> ownedIds, CancellationToken ct = default)
    {
        var errors = CheckOwnershipEnvelope(manifest, ownedIds).ToList();
        if (manifest.FrozenDay is null) errors.Add("EXECUTION_DAY_NOT_FROZEN");
        errors.AddRange(manifest.ValidateAcquisition().Select(x => "ACQUISITION:" + x));
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        // Invalid/pending plans must never open either database connection.
        if (errors.Count != 0) return new(errors, counts);
        if (runtime.ChangeTracker.HasChanges() || historicalRead.ChangeTracker.HasChanges()) return new(["VERIFIER_REQUIRES_NO_PENDING_WRITES"], counts);
        var runtimeConnection = new SqlConnectionStringBuilder(runtime.Database.GetDbConnection().ConnectionString);
        var historicalConnection = new SqlConnectionStringBuilder(historicalRead.Database.GetDbConnection().ConnectionString);
        if (runtimeConnection.DataSource != "." || runtimeConnection.InitialCatalog != "PetHotel" || runtimeConnection.IntegratedSecurity || runtimeConnection.UserID != "pethotel_app"
            || historicalConnection.DataSource != "." || historicalConnection.InitialCatalog != "PetHotel" || !historicalConnection.IntegratedSecurity)
            return new(["VERIFIER_DEVELOPMENT_PRINCIPAL_MISMATCH"], counts);
        await historicalRead.Database.OpenConnectionAsync(ct);
        await using (var query = historicalRead.Database.GetDbConnection().CreateCommand())
        {
            query.CommandText = "SELECT CONVERT(nvarchar(36),database_guid) FROM sys.database_recovery_status WHERE database_id=DB_ID()";
            if (!string.Equals(Convert.ToString(await query.ExecuteScalarAsync(ct)), "53a98005-ef14-4f87-b41d-4aab688ae9d7", StringComparison.OrdinalIgnoreCase))
                return new(["VERIFIER_DATABASE_GUID_MISMATCH"], counts);
        }
        await runtime.Database.OpenConnectionAsync(ct);
        await using (var query = runtime.Database.GetDbConnection().CreateCommand())
        {
            query.CommandText = "SELECT ORIGINAL_LOGIN()";
            if (!string.Equals(Convert.ToString(await query.ExecuteScalarAsync(ct)), "pethotel_app", StringComparison.Ordinal))
                return new(["VERIFIER_RUNTIME_LOGIN_MISMATCH"], counts);
        }

        Guid Id(string kind, string key) => ownedIds[kind + ":" + key];
        Guid[] Ids(string kind) => ownedIds.Where(x => x.Key.StartsWith(kind + ":", StringComparison.Ordinal)).Select(x => x.Value).ToArray();
        void Need(bool valid, string code) { if (!valid) errors.Add(code); }
        Guid Owner(string key) => key == "CUSTOMER_CANONICAL" ? CanonicalCustomerProfile : Id("CustomerProfile", key);
        var userIds = Ids("User"); var profileIds = Ids("CustomerProfile"); var petIds = Ids("Pet");
        var typeIds = Ids("RoomType"); var roomIds = Ids("Room"); var amenityIds = Ids("Amenity"); var assetIds = Ids("MediaAsset");
        var contactIds = Ids("EmergencyContact"); var rateIds = Ids("RoomPricingTier"); var feeIds = Ids("SurchargeRule"); var blockIds = Ids("RoomMaintenanceBlock"); var photoIds = Ids("RoomTypeMedia");
        var users = await runtime.Users.AsNoTracking().Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var profiles = await runtime.CustomerProfiles.AsNoTracking().Where(x => profileIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var pets = await runtime.Pets.AsNoTracking().Where(x => petIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var contacts = await runtime.EmergencyContacts.AsNoTracking().Where(x => contactIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var types = await runtime.RoomTypes.AsNoTracking().Where(x => typeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var rooms = await runtime.Rooms.AsNoTracking().Where(x => roomIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var amenities = await runtime.Amenities.AsNoTracking().Where(x => amenityIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var links = await runtime.RoomTypeAmenities.AsNoTracking().Where(x => typeIds.Contains(x.RoomTypeId) || amenityIds.Contains(x.AmenityId)).ToArrayAsync(ct);
        var rates = await runtime.RoomPricingTiers.AsNoTracking().Where(x => rateIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var fees = await runtime.SurchargeRules.AsNoTracking().Where(x => feeIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var blocks = await runtime.RoomMaintenanceBlocks.AsNoTracking().Where(x => blockIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var photos = await runtime.RoomTypeMedias.AsNoTracking().Where(x => photoIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var petPhotos = await runtime.Set<PetPhoto>().AsNoTracking().Where(x => assetIds.Contains(x.MediaAssetId)).ToDictionaryAsync(x => x.MediaAssetId, ct);
        var assets = await runtime.MediaAssets.AsNoTracking().Where(x => assetIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var tableCounts = new Dictionary<string, int>
        {
            ["AspNetUsers"] = users.Count, ["CustomerProfile"] = profiles.Count, ["Pet"] = pets.Count, ["EmergencyContact"] = contacts.Count,
            ["RoomType"] = types.Count, ["Room"] = rooms.Count, ["Amenity"] = amenities.Count, ["RoomTypeAmenity"] = links.Length,
            ["RoomPricingTier"] = rates.Count, ["SurchargeRule"] = fees.Count, ["RoomMaintenanceBlock"] = blocks.Count,
            ["RoomTypeMedia"] = photos.Count, ["PetPhoto"] = petPhotos.Count, ["MediaAsset"] = assets.Count
        };
        foreach (var pair in tableCounts) { counts[pair.Key] = pair.Value; Need(pair.Value == DevelopmentDemoDataManifest.ExpectedCounts[pair.Key], "SQL_COUNT:" + pair.Key); }
        if (errors.Count != 0) return new(errors, counts); // Never assume missing rows or substitute placeholders.

        var memberships = await (from ur in runtime.UserRoles.AsNoTracking() join role in runtime.Roles.AsNoTracking() on ur.RoleId equals role.Id where userIds.Contains(ur.UserId) select new { ur.UserId, role.NormalizedName }).ToArrayAsync(ct);
        counts["AuxiliaryCustomerMemberships"] = memberships.Length;
        Need(memberships.Length == 90 && memberships.All(x => x.NormalizedName == "CUSTOMER") && memberships.Select(x => x.UserId).Distinct().Count() == 90, "SYNTHETIC_CUSTOMER_MEMBERSHIPS");
        Need(!await runtime.StaffProfiles.AnyAsync(x => userIds.Contains(x.UserId), ct), "SYNTHETIC_STAFF_PROFILE");
        foreach (var row in manifest.Rows("customers"))
        {
            var key = S(row, "key")!; var user = users[Id("User", key)]; var profile = profiles[Id("CustomerProfile", key)];
            Need(user.Email == S(row, "Email") && user.FullName == S(row, "FullName") && user.AccountStatus == "ACTIVE" && user.DeactivatedAtUtc is null && !string.IsNullOrWhiteSpace(user.PasswordHash) && !string.IsNullOrWhiteSpace(user.SecurityStamp), "CUSTOMER_IDENTITY:" + key);
            Need(profile.UserId == user.Id && profile.RowVersion.Length > 0, "CUSTOMER_PROFILE:" + key);
            Need(profile.City==S(row,"City")&&profile.District==S(row,"District")&&profile.AddressLine==S(row,"AddressLine")&&profile.PreferredContactMethod==S(row,"PreferredContactMethod"),"CUSTOMER_PROFILE_FIELDS:"+key);
        }
        foreach (var row in manifest.Rows("pets"))
        {
            var key = S(row, "key")!; var pet = pets[Id("Pet", key)];
            Need(pet.CustomerId == Owner(S(row, "owner")!) && pet.PetCode == S(row, "PetCode") && pet.Name == S(row, "Name") && pet.Species == S(row, "Species") && pet.WeightKg == N(row, "WeightKg") && pet.Sex == S(row, "Sex") && pet.IsActive && pet.RowVersion.Length > 0, "PET_FIELDS_OR_OWNER:" + key);
            Need(pet.Breed==S(row,"Breed")&&pet.CoatColor==S(row,"CoatColor")&&pet.MicrochipNumber==S(row,"MicrochipNumber"),"PET_DECLARED_ATTRIBUTES:"+key);
            Need(pet.IsNeutered==NullableFlag(row,"IsNeutered"),"PET_NEUTER_DECLARATION:"+key);
            if(S(row,"AgeRepresentation")=="EstimatedAgeMonths")Need(pet.EstimatedAgeMonths==N(row,"AgeMonths")&&pet.BirthDate is null,"PET_ESTIMATED_AGE:"+key);
            var preferred = S(row, "PreferredContactNaturalKey");
            Need(pet.PreferredEmergencyContactId == (preferred is null ? null : Id("EmergencyContact", preferred)), "PET_PREFERRED_CONTACT:" + key);
            if (pet.PreferredEmergencyContactId is { } contact) Need(contacts.TryGetValue(contact, out var preferredContact) && preferredContact.CustomerId == pet.CustomerId, "CROSS_OWNER_CONTACT:" + key);
            var portrait = manifest.Rows("mediaSlots").SingleOrDefault(x => S(x, "Entity") == key && B(x, "SetAvatar"));
            Need(pet.AvatarMediaAssetId == (portrait.ValueKind == JsonValueKind.Undefined ? null : Id("MediaAsset", S(portrait, "key")!)), "PORTRAIT_ASSIGNMENT:" + key);
        }
        counts["DistinctPets"] = pets.Count; counts["DistinctSyntheticCustomers"] = profiles.Count;
        Need(pets.Values.Count(x => x.AvatarMediaAssetId is not null) == 144, "PORTRAIT_TOTAL");
        Need(pets.Values.Count(x => !petPhotos.Values.Any(photo => photo.PetId == x.Id)) == 16, "EMPTY_ALBUM_TOTAL");
        foreach (var row in manifest.Rows("emergencyContacts"))
        {
            var key = S(row, "key")!; var contact = contacts[Id("EmergencyContact", key)];
            Need(contact.CustomerId == Owner(S(row, "owner")!) && contact.FullName == S(row, "FullName") && contact.PhoneNumber == S(row, "PhoneNumber") && contact.Relationship == S(row, "Relationship") && contact.IsActive, "CONTACT_FIELDS_OR_OWNER:" + key);
        }
        foreach (var row in manifest.Rows("roomTypes"))
        {
            var key = S(row, "key")!; var type = types[Id("RoomType", key)];
            Need(type.Code == S(row, "Code") && type.Slug == S(row, "Slug") && type.Name == S(row, "Name") && type.TargetSpecies == S(row, "TargetSpecies") && type.MinWeightKg == N(row, "MinWeightKg") && type.MaxWeightKg == N(row, "MaxWeightKg") && type.MaxSlotsPerRoom == N(row, "MaxSlotsPerRoom") && type.IsActive && type.RowVersion.Length > 0, "TYPE_FIELDS:" + key);
            Need(type.AreaSqm==N(row,"AreaSqm")&&type.LengthCm==N(row,"LengthCm")&&type.WidthCm==N(row,"WidthCm")&&type.HeightCm==N(row,"HeightCm")&&type.MaxHeightCm==N(row,"MaxHeightCm")&&type.MaxCombinedWeightKg==N(row,"MaxCombinedWeightKg"),"TYPE_PHYSICAL_FIELDS:"+key);
            Need(type.IsPublished == B(row, "PublishAfterReadiness"), "TYPE_PUBLICATION:" + key);
            Need(photos.Values.Count(x => x.RoomTypeId == type.Id && x.IsPrimary) == 1, "TYPE_PRIMARY_PHOTO:" + key);
            var tierRows = rates.Values.Where(x => x.RoomTypeId == type.Id).Select(x => new RateRow(x.Id, x.RoomTypeId, x.TierName, x.MinWeightKg, x.MaxWeightKg, x.PricePerNightVnd, x.AdditionalPetPricePerNightVnd, x.EffectiveFrom, x.EffectiveTo, x.IsActive)).ToArray();
            for (var i = 0; i < tierRows.Length; i++) for (var j = i + 1; j < tierRows.Length; j++) Need(!PricingRules.RatesOverlap(tierRows[i], tierRows[j]), "RATE_OVERLAP:" + key);
            if (type.IsPublished && tierRows.Length != 0) Need(!PricingRules.Coverage(type.MinWeightKg, type.MaxWeightKg, tierRows, manifest.FrozenDay!.Value).Any(x => x.Kind is "NO_RATE" or "AMBIGUOUS_RATE"), "RATE_COVERAGE:" + key);
        }
        counts["ActivePublishedProducts"] = types.Values.Count(x => x.IsActive && x.IsPublished);
        Need(counts["ActivePublishedProducts"] == 9, "PUBLISHED_NINE");
        foreach (var row in manifest.Rows("rooms"))
        {
            var key = S(row, "key")!; var room = rooms[Id("Room", key)]; var type = types[Id("RoomType", S(row, "RoomType")!)];
            Need(room.RoomTypeId == type.Id && room.RoomCode == S(row, "RoomCode") && room.FloorOrZone == PetHotel.Infrastructure.Application.Inventory.InventoryRules.Zone(S(row, "FloorOrZone")) && room.SlotCapacity == N(row, "SlotCapacity") && room.SlotCapacity <= type.MaxSlotsPerRoom && room.OperationalStatus == S(row, "FinalStatus") && room.IsActive && room.RowVersion.Length > 0, "ROOM_FIELDS_OR_PARENT:" + key);
        }
        counts["DistinctPhysicalRooms"] = rooms.Count;
        foreach(var row in manifest.Rows("amenities"))
        {
            var key=S(row,"key")!;var amenity=amenities[Id("Amenity",key)];
            Need(amenity.Code==S(row,"Code")&&amenity.Name==S(row,"Name")&&amenity.Category==S(row,"Category")&&amenity.IconKey==S(row,"IconKey")&&amenity.IsFilterable==B(row,"IsFilterable")&&amenity.IsActive,"AMENITY_FIELDS:"+key);
        }
        var expectedLinks = manifest.Rows("roomTypeAmenities").Select(row => (Id("RoomType", S(row, "RoomType")!), Id("Amenity", S(row, "Amenity")!))).ToHashSet();
        Need(links.Length == expectedLinks.Count && links.All(x => expectedLinks.Contains((x.RoomTypeId, x.AmenityId))), "EXACT_OWNED_AMENITY_LINKS");
        foreach (var row in manifest.Rows("pricingTiers"))
        {
            var key = S(row, "key")!; var rate = rates[Id("RoomPricingTier", key)];
            Need(rate.RoomTypeId == Id("RoomType", S(row, "RoomType")!) && rate.TierName == S(row, "TierName") && rate.MinWeightKg == N(row, "MinWeightKg") && rate.MaxWeightKg == N(row, "MaxWeightKg") && rate.PricePerNightVnd == N(row, "PricePerNightVnd") && rate.AdditionalPetPricePerNightVnd == N(row, "AdditionalPetPricePerNightVnd") && rate.EffectiveFrom == Day(row, "EffectiveFromOffsetDays", manifest.FrozenDay!.Value) && rate.EffectiveTo == Day(row, "EffectiveToOffsetDays", manifest.FrozenDay.Value) && rate.IsActive, "RATE_SNAPSHOT_FIELDS:" + key);
            Need(rate.CreatedByUserId==CanonicalAdmin,"RATE_ACTOR:"+key);
        }
        foreach(var row in manifest.Rows("surchargeRules"))
        {
            var key=S(row,"key")!;var fee=fees[Id("SurchargeRule",key)];
            Need(fee.Code==S(row,"Code")&&fee.Name==S(row,"Name")&&fee.RuleCategory==S(row,"Category")&&fee.CalculationMethod==S(row,"CalculationMethod")&&fee.FlatAmountVnd==N(row,"FlatAmountVnd")&&fee.RatePercent==N(row,"RatePercent")&&fee.AppliesFromDate==Day(row,"EffectiveFromOffsetDays",manifest.FrozenDay!.Value)&&fee.AppliesToDate==Day(row,"EffectiveToOffsetDays",manifest.FrozenDay.Value)&&fee.IsActive&&fee.IsPubliclyListed,"SURCHARGE_FIELDS:"+key);
        }
        foreach (var row in manifest.Rows("maintenanceBlocks"))
        {
            var key = S(row, "key")!; var block = blocks[Id("RoomMaintenanceBlock", key)];
            Need(block.RoomId == Id("Room", S(row, "Room")!) && block.StartDate == Day(row, "StartOffsetDays", manifest.FrozenDay!.Value) && block.EndDate == Day(row, "EndOffsetDays", manifest.FrozenDay.Value) && block.Status == S(row, "FinalStatus") && block.CreatedByUserId == CanonicalAdmin, "MAINTENANCE_FIELDS:" + key);
        }
        foreach (var slot in manifest.Rows("mediaSlots"))
        {
            var key = S(slot, "key")!; var asset = assets[Id("MediaAsset", key)]; var room = S(slot, "Category") == "ROOM_TYPE_PUBLIC";
            Need(asset.AssetCategory == S(slot, "Category") && asset.VisibilityScope == S(slot, "Visibility") && asset.LifecycleStatus == "ACTIVE" && asset.MediaKind == "IMAGE" && asset.ContentType == "image/jpeg" && asset.SizeBytes > 0 && asset.Sha256Checksum.Length == 64 && !string.IsNullOrWhiteSpace(asset.StorageObjectKey), "MEDIA_METADATA:" + key);
            if (room)
            {
                var photo = photos[Id("RoomTypeMedia", key)];
                Need(asset.OwnerCustomerId is null && asset.UploadedByUserId == CanonicalAdmin && asset.StorageProvider == "LOCAL_ROOM_CATALOG" && photo.RoomTypeId == Id("RoomType", S(slot, "Entity")!) && photo.MediaAssetId == asset.Id && photo.IsPrimary == B(slot, "IsPrimary") && CatalogSource.Kind(photo.Caption) == "ILLUSTRATION", "PUBLIC_MEDIA_ISOLATION:" + key);
            }
            else
            {
                var pet = pets[Id("Pet", S(slot, "Entity")!)]; var photo = petPhotos[Id("PetPhoto", key)];
                var ownerUser = profiles.TryGetValue(pet.CustomerId, out var profile) ? profile.UserId : CanonicalCustomer;
                Need(asset.OwnerCustomerId == pet.CustomerId && asset.UploadedByUserId == ownerUser && asset.StorageProvider == "LOCAL_PRIVATE_PET" && photo.PetId == pet.Id && photo.MediaAssetId == asset.Id, "PRIVATE_MEDIA_OWNERSHIP:" + key);
            }
        }
        // These are independent read-only checks, never future-module fixture creation or runtime privilege requests.
        Need(!await historicalRead.Bookings.AnyAsync(x => profileIds.Contains(x.CustomerId), ct), "FUTURE_SYNTHETIC_BOOKING");
        Need(!await historicalRead.BookingPetItems.AnyAsync(x => petIds.Contains(x.PetId) || typeIds.Contains(x.RequestedRoomTypeId), ct), "FUTURE_BOOKING_ITEM");
        Need(!await historicalRead.RoomAllocations.AnyAsync(x => roomIds.Contains(x.RoomId), ct), "FUTURE_ROOM_ALLOCATION");
        Need(!await historicalRead.PetHealthProfiles.AnyAsync(x => petIds.Contains(x.PetId), ct), "FUTURE_HEALTH_PROFILE");
        Need(!await historicalRead.PetVaccinations.AnyAsync(x => petIds.Contains(x.PetId), ct), "FUTURE_VACCINATION");
        Need(!await historicalRead.PetMedicationInstructions.AnyAsync(x => petIds.Contains(x.PetId), ct), "FUTURE_MEDICATION");
        Need(!await historicalRead.BookingChargeLines.AnyAsync(x => x.SourceRuleId != null && (rateIds.Contains(x.SourceRuleId.Value) || feeIds.Contains(x.SourceRuleId.Value)), ct), "FUTURE_PRICE_USAGE");
        Need(!await historicalRead.StayRecords.AnyAsync(x => roomIds.Contains(x.AssignedRoomId), ct), "FUTURE_STAY");
        Need(!runtime.ChangeTracker.HasChanges() && !historicalRead.ChangeTracker.HasChanges(), "VERIFIER_CHANGED_STATE");
        return new(errors, counts);
    }

    public static async Task<IReadOnlyList<string>> VerifyStoredMedia(IPetMediaStore petStore, IRoomCatalogMediaStore roomStore,
        IReadOnlyCollection<MediaAsset> assets, CancellationToken ct = default)
    {
        var errors = new List<string>();
        if (assets.Count != 184 || assets.Select(x => x.Id).Distinct().Count() != 184) errors.Add("STORED_MEDIA_ASSET_TOTAL");
        foreach (var asset in assets)
        {
            if (asset.StorageProvider is not ("LOCAL_PRIVATE_PET" or "LOCAL_ROOM_CATALOG")) { errors.Add("STORED_MEDIA_PROVIDER:" + asset.Id); continue; }
            var store = asset.StorageProvider == "LOCAL_ROOM_CATALOG" ? roomStore : petStore;
            var full = await store.Read(asset.StorageObjectKey, false, ct); var thumb = await store.Read(asset.StorageObjectKey, true, ct);
            if (!Jpeg(full) || !Jpeg(thumb)) errors.Add("STORED_MEDIA_MISSING_OR_INVALID:" + asset.Id);
            if (full is not null && (full.LongLength != asset.SizeBytes || !Convert.ToHexString(SHA256.HashData(full)).Equals(asset.Sha256Checksum, StringComparison.OrdinalIgnoreCase))) errors.Add("STORED_MEDIA_PROCESSED_HASH:" + asset.Id);
        }
        return errors;
    }

    private static bool Jpeg(byte[]? bytes)
    {
        if(bytes is not {Length:>=4} || bytes[0]!=0xff || bytes[1]!=0xd8 || bytes[^2]!=0xff || bytes[^1]!=0xd9)return false;
        try
        {
            using var data=SKData.CreateCopy(bytes);using var codec=SKCodec.Create(data);
            if(codec is null||codec.EncodedFormat!=SKEncodedImageFormat.Jpeg||codec.Info.Width<=0||codec.Info.Height<=0||codec.Info.Width>4096||codec.Info.Height>4096||(long)codec.Info.Width*codec.Info.Height>4*1024*1024)return false;
            using var bitmap=new SKBitmap(codec.Info);return codec.GetPixels(bitmap.Info,bitmap.GetPixels())==SKCodecResult.Success;
        }
        catch(Exception error) when(error is ArgumentException or InvalidOperationException) {return false;}
    }
    private static string? S(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static decimal? N(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDecimal() : null;
    private static bool B(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
    private static bool? NullableFlag(JsonElement row,string name)=>row.TryGetProperty(name,out var value)&&value.ValueKind is JsonValueKind.True or JsonValueKind.False?value.GetBoolean():null;
    private static DateOnly? Day(JsonElement row, string name, DateOnly firstDay) => N(row, name) is { } offset ? firstDay.AddDays((int)offset) : null;
}
