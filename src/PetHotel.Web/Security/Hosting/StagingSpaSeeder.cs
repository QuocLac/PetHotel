using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Grooming;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Web.Security.Hosting;

// Offline fixtures for the marked Staging database. Password normalization is explicitly opt-in.
internal static class StagingSpaSeeder
{
    private const string Email = "customer2@mypet.example.test";
    private const string Care = "/images/design-demo/grooming-care.jpg";
    private const string Bath = "/images/mypet/mypet-spa-01-hydro-wellness.jpg";
    private const string Cat = "/images/mypet/mypet-spa-04-cat-conservatory.jpg";
    private static Guid Key(string name) => new(SHA256.HashData(Encoding.UTF8.GetBytes("MyPet.Staging.Spa.v1:" + name)).AsSpan(0, 16));

    private sealed record Offer(string Key, string Category, string Name, string Description, string Cover,
        int Price, int Minutes, string[] Components, bool Cats = true);

    private static readonly Offer[] Offers =
    [
        new("bath", "Tắm & chăm sóc lông", "Tắm sạch và sấy dưỡng", "Tắm với sản phẩm phù hợp bộ lông, xả sạch, sấy khô nhẹ nhàng và chải lông hoàn thiện.", Bath, 120_000, 45, []),
        new("deshed", "Tắm & chăm sóc lông", "Chải lông và giảm rụng", "Gỡ lông chết bằng dụng cụ phù hợp, chải từng vùng và kiểm tra tình trạng da.", Care, 90_000, 30, []),
        new("nails", "Vệ sinh & cắt tỉa", "Cắt móng và chăm sóc bàn chân", "Cắt móng, làm mịn đầu móng và vệ sinh bàn chân theo mức hợp tác của bé.", Care, 60_000, 15, []),
        new("ears", "Vệ sinh & cắt tỉa", "Vệ sinh tai và vùng mắt", "Làm sạch nhẹ vùng ngoài tai và quanh mắt; ngừng khi bé khó chịu hoặc có dấu hiệu bất thường.", Cat, 50_000, 15, []),
        new("trim", "Vệ sinh & cắt tỉa", "Cắt tỉa tạo kiểu cho chó", "Tư vấn kiểu phù hợp, cắt tỉa theo bộ lông và vệ sinh các vùng cần thiết.", Care, 180_000, 60, [], false),
        new("cat-care", "Tắm & chăm sóc lông", "Chăm sóc mèo nhẹ nhàng", "Chải lông, vệ sinh nhẹ và cho mèo nghỉ theo nhịp thích nghi; không ép tắm khi bé căng thẳng.", Cat, 150_000, 45, []),
        new("fresh", "Gói chăm sóc", "Gói Fresh & Clean", "Gói tắm sấy kết hợp chăm sóc bàn chân và vệ sinh tai, mắt.", Bath, 205_000, 75, ["bath", "nails", "ears"]),
        new("style", "Gói chăm sóc", "Gói MyPet Signature", "Tắm sấy, cắt tỉa tạo kiểu, cắt móng và hoàn thiện bộ lông cho chó.", Care, 320_000, 120, ["bath", "trim", "nails"], false),
        new("cat-comfort", "Gói chăm sóc", "Gói Cat Comfort", "Chăm sóc lông mèo, vệ sinh tai mắt và chăm sóc móng theo nhịp của bé.", Cat, 230_000, 75, ["cat-care", "ears", "nails"])
    ];

    internal static async Task<int> Run(bool resetTestPasswords = false)
    {
        var stage = "GUARD";
        try
        {
            var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ConnectionStrings__StagingSetupDb") ?? "");
            if (!OperatingSystem.IsWindows() || connection.DataSource != "lpc:(local)" ||
                connection.InitialCatalog != "PetHotel_Staging" || !connection.IntegratedSecurity)
                throw new InvalidOperationException("Only local Windows staging setup is allowed.");
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options);
            await db.Database.OpenConnectionAsync();
            await using (var cmd = db.Database.GetDbConnection().CreateCommand())
            {
                cmd.CommandText = """
                    SELECT CASE WHEN DB_NAME()=N'PetHotel_Staging' AND IS_SRVROLEMEMBER('sysadmin')=1
                    AND EXISTS (SELECT 1 FROM sys.extended_properties WHERE class=0 AND name=N'MyPet.Staging'
                      AND CONVERT(nvarchar(100),value)=N'LOCAL_SYNTHETIC_V1') THEN 1 ELSE 0 END
                    """;
                if (Convert.ToInt32(await cmd.ExecuteScalarAsync()) != 1) throw new InvalidOperationException("Invalid staging marker or identity.");
            }
            stage = "COVER_CHECK";
            foreach (var cover in Offers.Select(o => o.Cover).Distinct())
                if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", cover.TrimStart('/').Replace('/', Path.DirectorySeparatorChar))))
                    throw new FileNotFoundException("Required local cover missing.");
            stage = "TRANSACTION";
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var now = DateTime.UtcNow;
            var role = await db.Roles.SingleAsync(r => r.NormalizedName == "CUSTOMER");
            var userId = Key("customer");
            var user = await db.Users.SingleOrDefaultAsync(u => u.Id == userId || u.NormalizedEmail == Email.ToUpperInvariant());
            if (user is not null && (user.Id != userId || user.NormalizedEmail != Email.ToUpperInvariant() ||
                user.AccountStatus != "ACTIVE" || !await db.UserRoles.AnyAsync(r => r.UserId == userId && r.RoleId == role.Id) ||
                await db.UserRoles.AnyAsync(r => r.UserId == userId && r.RoleId != role.Id)))
                throw new InvalidOperationException("Customer email or role collision.");
            if (user is null)
            {
                const string password = "Customer123";
                user = new ApplicationUser { Id = userId, UserName = Email, NormalizedUserName = Email.ToUpperInvariant(),
                    Email = Email, NormalizedEmail = Email.ToUpperInvariant(), EmailConfirmed = true, FullName = "Nguyễn Minh Anh",
                    AccountStatus = "ACTIVE", SecurityStamp = Guid.NewGuid().ToString("N"), ConcurrencyStamp = Guid.NewGuid().ToString("N"),
                    CreatedAtUtc = now, UpdatedAtUtc = now, LockoutEnabled = true };
                user.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(user, password);
                db.Users.Add(user);
                db.UserRoles.Add(new() { UserId = userId, RoleId = role.Id });
            }
            var profile = await db.CustomerProfiles.SingleOrDefaultAsync(c => c.UserId == userId);
            if (profile is null)
            {
                profile = new CustomerProfile { Id = Key("profile"), UserId = userId, City = "TP. Hồ Chí Minh",
                    PreferredContactMethod = "EMAIL", CreatedAtUtc = now, UpdatedAtUtc = now };
                db.CustomerProfiles.Add(profile);
            }
            await db.SaveChangesAsync();

            stage = "PETS";
            var pets = new List<Pet>();
            foreach (var (key, name, species, breed, weight, color, sex, age) in new[]
            {
                ("milo", "Milo", "DOG", "Poodle", 6.5m, "Nâu kem", "MALE", 36),
                ("mochi", "Mochi", "CAT", "Mèo Anh lông ngắn", 4.2m, "Xám xanh", "FEMALE", 28),
                ("luna", "Luna", "DOG", "Golden Retriever", 24.5m, "Vàng", "FEMALE", 42)
            })
            {
                var pet = await db.Pets.SingleOrDefaultAsync(x => x.Id == Key(key));
                if (pet is null)
                {
                    pet = new Pet { Id = Key(key), CustomerId = profile.Id, Name = name, NormalizedName = name.ToUpperInvariant(),
                        Species = species, Breed = breed, WeightKg = weight, CoatColor = color, Sex = sex, EstimatedAgeMonths = age,
                        IsNeutered = true, IsActive = true, CreatedAtUtc = now, UpdatedAtUtc = now };
                    db.Pets.Add(pet);
                    db.PetHealthProfiles.Add(new() { PetId = pet.Id, BehavioralNotes = "Cần làm quen với groomer trước khi chăm sóc.",
                        FeedingScheduleNote = "Theo lịch ăn tại nhà.", SpecialCareInstructions = "Cho bé nghỉ nếu có dấu hiệu căng thẳng.",
                        UpdatedAtUtc = now, UpdatedByUserId = userId });
                }
                if (pet.CustomerId != profile.Id) throw new InvalidOperationException("Pet ownership collision.");
                pets.Add(pet);
            }
            await db.SaveChangesAsync();

            stage = "CATALOG";
            var categories = new Dictionary<string, GroomingCategory>();
            foreach (var name in Offers.Select(o => o.Category).Distinct())
            {
                var category = await db.Set<GroomingCategory>().SingleOrDefaultAsync(c => c.Name == name);
                if (category is null) { category = new() { Id = Key("category:" + name), Name = name }; db.Add(category); }
                if (!category.IsActive) throw new InvalidOperationException("Existing category is inactive.");
                categories.Add(name, category);
            }
            await db.SaveChangesAsync();
            var catalog = new Dictionary<string, GroomingService>();
            foreach (var offer in Offers)
            {
                var category = categories[offer.Category];
                var service = await db.Set<GroomingService>().Include(s => s.Rates).Include(s => s.Components).ThenInclude(c => c.Service)
                    .SingleOrDefaultAsync(s => s.Id == Key("service:" + offer.Key));
                if (service is null)
                {
                    if (await db.Set<GroomingService>().AnyAsync(s => s.CategoryId == category.Id && s.Name == offer.Name))
                        throw new InvalidOperationException("Existing service name collision; no records changed.");
                    service = new() { Id = Key("service:" + offer.Key), CategoryId = category.Id, Name = offer.Name,
                        Description = offer.Description, CoverPath = offer.Cover, IsPackage = offer.Components.Length > 0 };
                    foreach (var component in offer.Components)
                        service.Components.Add(new() { PackageId = service.Id, ServiceId = catalog[component].Id, Service = catalog[component] });
                    foreach (var species in (offer.Key is "cat-care" or "cat-comfort" ? new[] { "CAT" } : offer.Cats ? new[] { "DOG", "CAT" } : new[] { "DOG" }))
                    foreach (var coat in new[] { "SHORT", "LONG" })
                    {
                        decimal[] bands = species == "DOG" ? [0, 5, 10, 20, 35] : [0, 5, 8];
                        for (var i = 0; i < bands.Length; i++)
                        {
                            var extra = i * 25_000 + (coat == "LONG" ? 20_000 : 0);
                            service.Rates.Add(new() { Id = Key($"rate:{offer.Key}:{species}:{coat}:{i}"), ServiceId = service.Id,
                                Species = species, Coat = coat, FromKg = bands[i], UnderKg = i + 1 < bands.Length ? bands[i + 1] : null,
                                Price = offer.Price + extra, Minutes = offer.Minutes + i * 10 + (coat == "LONG" ? 10 : 0), BufferMinutes = 15 });
                        }
                    }
                    db.Add(service);
                    await db.SaveChangesAsync();
                }
                if (!service.IsActive || service.CoverPath is null || !service.Rates.Any(r => r.IsActive))
                    throw new InvalidOperationException("Seed service no longer active or missing cover/rates.");
                catalog.Add(offer.Key, service);
            }

            stage = "SHIFTS";
            var staff = await (from s in db.StaffProfiles join u in db.Users on s.UserId equals u.Id
                where s.IsActiveDuty && u.AccountStatus == "ACTIVE" &&
                    (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id
                     where m.UserId == u.Id && r.NormalizedName == "STAFF" select m).Any()
                orderby u.FullName, u.Id select u.Id).FirstOrDefaultAsync();
            var today = DateOnly.FromDateTime(GroomingRules.InVietnam(now));
            if (staff != Guid.Empty)
            {
                foreach (var service in catalog.Values)
                    if (!await db.Set<GroomingCapability>().AnyAsync(c => c.StaffUserId == staff && c.ServiceId == service.Id))
                        db.Add(new GroomingCapability { StaffUserId = staff, ServiceId = service.Id });
                for (var i = 0; i < 28; i++)
                {
                    var date = today.AddDays(i);
                    if (date.DayOfWeek == DayOfWeek.Monday) continue;
                    var start = GroomingRules.Utc(date.ToDateTime(new TimeOnly(8, 0)));
                    var end = GroomingRules.Utc(date.ToDateTime(new TimeOnly(18, 0)));
                    if (!await db.Set<GroomingShift>().AnyAsync(s => s.StaffUserId == staff && s.StartsAtUtc < end && start < s.EndsAtUtc))
                        db.Add(new GroomingShift { Id = Key($"shift:{staff:N}:{date:yyyyMMdd}"), StaffUserId = staff,
                            StartsAtUtc = start, EndsAtUtc = end, Note = "Ca chăm sóc Spa" });
                }
                await db.SaveChangesAsync();
            }

            stage = "APPOINTMENTS";
            // Pending booking for the second customer's independent access/confirmation test.
            var upcoming = today.AddDays(2);
            if (upcoming.DayOfWeek == DayOfWeek.Monday) upcoming = upcoming.AddDays(1);
            var appointmentId = Key("pending");
            if (!await db.Set<GroomingAppointment>().AnyAsync(a => a.Id == appointmentId))
            {
                var service = catalog["fresh"];
                var pet = pets[0];
                var rate = service.Rates.Single(r => GroomingRules.Fits(r, pet.Species, "LONG", pet.WeightKg));
                var line = GroomingRules.Snapshot(service, rate);
                line.AcceptedByUserId = userId; line.AcceptedAtUtc = now;
                var start = GroomingRules.Utc(upcoming.ToDateTime(new TimeOnly(10, 0)));
                db.Add(new GroomingAppointment { Id = appointmentId, RequestKey = Key("pending-request"), CustomerId = profile.Id,
                    PetId = pet.Id, PetName = pet.Name, Species = pet.Species, Coat = "LONG", QuotedWeightKg = pet.WeightKg,
                    Status = GroomingStatus.Pending, StartsAtUtc = start, ReservedUntilUtc = start.AddMinutes(line.Minutes + line.BufferMinutes),
                    CreatedAtUtc = now, OriginalQuote = line.Price, CustomerNote = "Bé cần làm quen trước khi sấy.", Lines = [line],
                    Events = [new() { Id = Guid.NewGuid(), ActorUserId = userId, OccurredAtUtc = now, Kind = GroomingEventKind.Requested,
                        Note = "MyPet đã nhận yêu cầu đặt lịch.", VisibleToCustomer = true }] });
            }
            // Ready-for-pickup history enables the payment flow without manufacturing a successful receipt.
            if (staff != Guid.Empty && !await db.Set<GroomingAppointment>().AnyAsync(a => a.Id == Key("ready")))
            {
                var service = catalog["cat-comfort"]; var pet = pets[1];
                var rate = service.Rates.Single(r => GroomingRules.Fits(r, pet.Species, "SHORT", pet.WeightKg));
                var start = GroomingRules.Utc(today.AddDays(-1).ToDateTime(new TimeOnly(14, 0)));
                var end = start.AddMinutes(rate.Minutes);
                var line = GroomingRules.Snapshot(service, rate);
                line.Status = GroomingLineStatus.Completed; line.AcceptedByUserId = userId; line.AcceptedAtUtc = start.AddDays(-1);
                var events = new List<GroomingEvent>();
                foreach (var (kind, at, actor, note) in new (GroomingEventKind, DateTime, Guid, string)[]
                {
                    (GroomingEventKind.Requested, start.AddDays(-1), userId, "Đã nhận yêu cầu đặt lịch."),
                    (GroomingEventKind.Confirmed, start.AddHours(-2), staff, "Đã xác nhận lịch."),
                    (GroomingEventKind.CheckedIn, start.AddMinutes(-5), staff, "Đã tiếp nhận bé."),
                    (GroomingEventKind.Started, start, staff, "Bắt đầu chăm sóc."),
                    (GroomingEventKind.Ready, end, staff, "Bé đã hoàn tất chăm sóc và sẵn sàng được đón.")
                }) events.Add(new() { Id = Guid.NewGuid(), ActorUserId = actor, Kind = kind, OccurredAtUtc = at, Note = note, VisibleToCustomer = true });
                db.Add(new GroomingAppointment { Id = Key("ready"), RequestKey = Key("ready-request"), CustomerId = profile.Id,
                    PetId = pet.Id, PetName = pet.Name, Species = pet.Species, Coat = "SHORT", QuotedWeightKg = pet.WeightKg,
                    IntakeWeightKg = pet.WeightKg, StaffUserId = staff, PerformedByUserId = staff, Status = GroomingStatus.ReadyForPickup,
                    StartsAtUtc = start, ReservedUntilUtc = end.AddMinutes(rate.BufferMinutes), CreatedAtUtc = start.AddDays(-1),
                    ConfirmedAtUtc = start.AddHours(-2), CheckedInAtUtc = start.AddMinutes(-5), StartedAtUtc = start,
                    WorkEndedAtUtc = end, OriginalQuote = line.Price, FinalAmount = line.Price, Lines = [line], Events = events });
            }
            await db.SaveChangesAsync();
            if (resetTestPasswords)
            {
                stage = "TEST_PASSWORDS";
                var memberships = await (from m in db.UserRoles join r in db.Roles on m.RoleId equals r.Id
                    select new { m.UserId, Role = r.NormalizedName }).ToArrayAsync();
                var passwords = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["CUSTOMER"] = "Customer123", ["STAFF"] = "Staff123", ["ADMIN"] = "Admin123"
                };
                var hasher = new PasswordHasher<ApplicationUser>();
                var counts = passwords.Keys.ToDictionary(k => k, _ => 0);
                var eligible = memberships.GroupBy(m => m.UserId)
                    .Where(g => g.Count() == 1 && g.Single().Role is not null && passwords.ContainsKey(g.Single().Role!))
                    .ToDictionary(g => g.Key, g => g.Single().Role!);
                foreach (var account in await db.Users.Where(u => u.AccountStatus == "ACTIVE").ToListAsync())
                {
                    if (!eligible.TryGetValue(account.Id, out var accountRole)) continue;
                    var password = passwords[accountRole];
                    if (account.PasswordHash is not null &&
                        hasher.VerifyHashedPassword(account, account.PasswordHash, password) == PasswordVerificationResult.Success)
                        continue;
                    account.PasswordHash = hasher.HashPassword(account, password);
                    account.SecurityStamp = Guid.NewGuid().ToString("N");
                    account.ConcurrencyStamp = Guid.NewGuid().ToString("N");
                    account.UpdatedAtUtc = now;
                    counts[accountRole]++;
                }
                await db.SaveChangesAsync();
                Console.WriteLine($"STAGING_TEST_PASSWORDS_UPDATED customer={counts["CUSTOMER"]} staff={counts["STAFF"]} admin={counts["ADMIN"]}");
            }
            await tx.CommitAsync();
            Console.WriteLine($"STAGING_SPA_SEED_OK customer={Email} services={catalog.Count} pets={pets.Count} staff={(staff == Guid.Empty ? "NONE" : staff.ToString("D"))}");
            Console.WriteLine($"Pending appointment: {Key("pending"):D}");
            if (staff != Guid.Empty) Console.WriteLine($"Ready for pickup: {Key("ready"):D}");
            else Console.WriteLine("STAGING_SPA_STAFF_REQUIRED: create an active STAFF profile and rerun to seed shifts and ready appointment.");
            return 0;
        }
        catch (Exception ex)
        {
            var sql = ex as SqlException ?? ex.InnerException as SqlException;
            Console.Error.WriteLine($"STAGING_SPA_SEED_FAILED stage={stage} type={ex.GetType().Name}" + (sql is null ? "" : $" sql_number={sql.Number}"));
            return 1;
        }
    }
}
