using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Application.Payments;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Tests.Integration.Persistence;

[CollectionDefinition("IsolatedSqlServer", DisableParallelization = true)]
public sealed class IsolatedSqlServerCollection : ICollectionFixture<SqlFixture>;

public sealed class SqlFixture
{
    private readonly Func<SqlIsolationSettings> _settingsProvider;
    private readonly string? _localBookingConnection;

    public SqlFixture()
        : this(SqlIsolationSettings.FromEnvironment)
    {
    }

    internal SqlFixture(Func<SqlIsolationSettings> settingsProvider)
    {
        _settingsProvider = settingsProvider ?? throw new ArgumentNullException(nameof(settingsProvider));
    }

    internal SqlFixture(SqlConnectionStringBuilder localBookingConnection)
        : this(SqlIsolationSettings.FromEnvironment)
    {
        _localBookingConnection = localBookingConnection.ConnectionString;
    }

    public async Task<AppDbContext> CreateAppDbContextAsync(CancellationToken cancellationToken = default, SandboxPaymentPolicy? paymentPolicy = null)
    {
        var db = CreateDbContext(paymentPolicy);
        try
        {
            await db.Database.OpenConnectionAsync(cancellationToken);
            return db;
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    internal AppDbContext CreateDbContext(SandboxPaymentPolicy? paymentPolicy = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(RuntimeConnection(), sql => sql.CommandTimeout(15));
        if (_localBookingConnection is null)
            options.AddInterceptors(SqlIsolationGuard.CreateEfCoreInterceptors(_settingsProvider));
        return new AppDbContext(options.Options, paymentPolicy);
    }

    public Task<SqlConnection> OpenAppConnectionAsync(CancellationToken cancellationToken = default) =>
        SqlIsolationGuard.OpenVerifiedRuntimeConnectionAsync(_settingsProvider, cancellationToken);

    public Task<SqlConnection> OpenCatalogConnectionAsync(CancellationToken cancellationToken = default) =>
        SqlIsolationGuard.OpenVerifiedCatalogConnectionAsync(_settingsProvider, cancellationToken);

    public Task<ServiceProvider> BuildRuntimeServiceProviderAsync(TimeProvider? clock = null, Action<IServiceCollection>? configure = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PetHotelDb"] = RuntimeConnection()
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(config);
        services.AddSingleton<PetHotel.Infrastructure.Application.PublicInformation.IPublicInformationReader, EmptyPublicInformation>();
        // The runtime registers TimeProvider; isolated SQL booking services require it too.
        services.AddSingleton<TimeProvider>(clock ?? TimeProvider.System);
        if (_localBookingConnection is null)
        {
            var interceptors = SqlIsolationGuard.CreateEfCoreInterceptors(_settingsProvider);
            services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(interceptors));
        }
        configure?.Invoke(services);
        return Task.FromResult(services.BuildServiceProvider());
    }

    private sealed class EmptyPublicInformation : PetHotel.Infrastructure.Application.PublicInformation.IPublicInformationReader
    {
        public Task<PetHotel.Infrastructure.Application.PublicInformation.PublicInformationSnapshot> Read(CancellationToken ct = default) =>
            Task.FromResult(new PetHotel.Infrastructure.Application.PublicInformation.PublicInformationSnapshot(null, [], null, []));

        public Task<PetHotel.Infrastructure.Application.PublicInformation.PublicPolicy?> Policy(string code, string? version = null,
            CancellationToken ct = default) => Task.FromResult<PetHotel.Infrastructure.Application.PublicInformation.PublicPolicy?>(null);
    }

    private string RuntimeConnection()
    {
        if (_localBookingConnection is not null)
            return _localBookingConnection;
        var settings = _settingsProvider();
        var (canonicalRuntimeConnection, _, _) = SqlIsolationGuard.ValidateIsolatedEndpointOffline(
            settings.RuntimeConnectionString, settings.AllowOptInFlag, settings.ExpectedMarkerId);
        return canonicalRuntimeConnection;
    }

    public static ApplicationUser NewActiveUser(string tag)
    {
        var suffix = Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        var email = $"{tag.ToLowerInvariant()}.{suffix.ToLowerInvariant()}@pethotel.example.com";
        var now = new DateTime(2026, 10, 31, 4, 0, 0, DateTimeKind.Utc);

        return new ApplicationUser
        {
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            PasswordHash = "AQAAAAIAAYagAAAAETestHashPlaceholderOnlyNotPlaintext==",
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("D"),
            PhoneNumber = "0901234567",
            PhoneNumberConfirmed = false,
            TwoFactorEnabled = false,
            LockoutEnabled = true,
            AccessFailedCount = 0,
            FullName = $"Test User {tag} {suffix}",
            AccountStatus = "ACTIVE",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public sealed record SeededBookingGraph(
        ApplicationUser StaffUser,
        ApplicationUser CustomerAUser,
        CustomerProfile CustomerA,
        Pet PetA1,
        Pet PetA2,
        ApplicationUser CustomerBUser,
        CustomerProfile CustomerB,
        Pet PetB1,
        RoomType RoomType,
        RoomPricingTier PricingTier,
        Room RoomR201);

    public async Task<SeededBookingGraph> SeedIsolatedGraphAsync()
    {
        await using var db = await CreateAppDbContextAsync();
        var now = new DateTime(2026, 10, 31, 4, 15, 0, DateTimeKind.Utc);
        var tag = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();

        var staffUser = NewActiveUser("staff");
        var custAUser = NewActiveUser("custa");
        var custBUser = NewActiveUser("custb");

        db.Users.AddRange(staffUser, custAUser, custBUser);
        await db.SaveChangesAsync();

        var customerA = new CustomerProfile
        {
            UserId = custAUser.Id,
            AddressLine = "101 Đường Nguyễn Trãi",
            District = "Quận 5",
            City = "TP.HCM",
            PreferredContactMethod = "PHONE",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var customerB = new CustomerProfile
        {
            UserId = custBUser.Id,
            AddressLine = "202 Đường Lê Lợi",
            District = "Quận 1",
            City = "TP.HCM",
            PreferredContactMethod = "ZALO",
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.CustomerProfiles.AddRange(customerA, customerB);
        await db.SaveChangesAsync();

        var petA1 = new Pet
        {
            CustomerId = customerA.Id,
            PetCode = $"PET-A1-{tag}",
            Name = "Mochi",
            NormalizedName = "MOCHI",
            Species = "DOG",
            Breed = "Corgi",
            Sex = "MALE",
            WeightKg = 8.50m,
            IsNeutered = true,
            CoatColor = "Vàng trắng",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var petA2 = new Pet
        {
            CustomerId = customerA.Id,
            PetCode = $"PET-A2-{tag}",
            Name = "Boba",
            NormalizedName = "BOBA",
            Species = "DOG",
            Breed = "Poodle",
            Sex = "FEMALE",
            WeightKg = 5.20m,
            IsNeutered = true,
            CoatColor = "Nâu",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var petB1 = new Pet
        {
            CustomerId = customerB.Id,
            PetCode = $"PET-B1-{tag}",
            Name = "Rex",
            NormalizedName = "REX",
            Species = "DOG",
            Breed = "Shiba",
            Sex = "MALE",
            WeightKg = 9.00m,
            IsNeutered = false,
            CoatColor = "Đỏ",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        var roomType = new RoomType
        {
            Code = $"DLX-{tag}",
            Slug = $"deluxe-dog-{tag.ToLowerInvariant()}",
            Name = $"Deluxe Dog Suite {tag}",
            TargetSpecies = "DOG",
            MinWeightKg = 0.00m,
            MaxWeightKg = 20.00m,
            MaxCombinedWeightKg = 45.00m,
            AreaSqm = 6.50m,
            MaxSlotsPerRoom = 3,
            ShortSummary = "Phòng rộng rãi cho cún cùng chủ",
            Description = "Phòng tiêu chuẩn điều hòa 24/7.",
            DisplayOrder = 1,
            IsPublished = true,
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Pets.AddRange(petA1, petA2, petB1);
        db.RoomTypes.Add(roomType);
        await db.SaveChangesAsync();

        var tier = new RoomPricingTier
        {
            RoomTypeId = roomType.Id,
            TierName = "Medium Dog <= 15kg",
            MinWeightKg = 0.00m,
            MaxWeightKg = 15.00m,
            PricePerNightVnd = 400_000m,
            AdditionalPetPricePerNightVnd = 120_000m,
            EffectiveFrom = new DateOnly(2026, 1, 1),
            EffectiveTo = null,
            IsActive = true,
            CreatedByUserId = staffUser.Id,
            CreatedAtUtc = now
        };

        var roomR201 = new Room
        {
            RoomCode = $"R201-{tag}",
            RoomTypeId = roomType.Id,
            FloorOrZone = "Floor 2",
            SlotCapacity = 3,
            OperationalStatus = "AVAILABLE",
            IsActive = true,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.RoomPricingTiers.Add(tier);
        db.Rooms.Add(roomR201);
        await db.SaveChangesAsync();

        return new SeededBookingGraph(
            staffUser,
            custAUser,
            customerA,
            petA1,
            petA2,
            custBUser,
            customerB,
            petB1,
            roomType,
            tier,
            roomR201);
    }
}
