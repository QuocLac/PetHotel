using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;
using PetHotel.Infrastructure.Persistence.Pets;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetDevelopmentFactAttribute : FactAttribute
{
    public PetDevelopmentFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("PET001_DEV_SQL_GO") != "enabled")
            Skip = "Opt-in Development SQL tests; creates tagged synthetic rows, no clone or legacy guard override.";
    }
}
[CollectionDefinition("PET001 Development SQL", DisableParallelization = true)]
public sealed class PetDevelopmentCollection;
internal sealed record DevelopmentSeed(Guid[] OwnedLivePetIds, Guid? AssignedSupportId, Guid? AssignedSupportPetId);

// Human Development-first policy 04433ca / eb39a03. This is a separate normal-Dev
// harness, not a bypass of the optional isolated SqlIsolationGuard suite.
internal sealed class PetDevelopmentFixture : IAsyncDisposable
{
    public ServiceProvider Provider { get; private set; } = null!;
    public DevelopmentSeed Receipt { get; private set; } = null!;
    public PetActor Customer { get; private set; } = null!;
    public PetActor Other { get; private set; } = null!;
    public PetActor Admin { get; private set; } = null!;
    public PetActor Staff { get; private set; } = null!;
    public Guid CustomerId { get; private set; }
    public Guid OtherId { get; private set; }
    public string RunTag { get; } = "PETDEV-" + Guid.NewGuid().ToString("N")[..16];
    public string Password { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(20)) + "a!";
    public Dictionary<string,string> Emails { get; } = [];
    public PetSqlFixture.SwitchObserver Observer { get; } = new();
    public PetSqlFixture.ControlledCodes Codes { get; } = new();
    public IPetProfileService Pets => Provider.GetRequiredService<IPetProfileService>();
    public IEmergencyContactService Contacts => Provider.GetRequiredService<IEmergencyContactService>();
    public IPetSupportService Support => Provider.GetRequiredService<IPetSupportService>();
    public string Runtime { get; private set; } = null!;
    private string Setup = null!;
    private string Evidence = null!;
    public async Task Initialize()
    {
        if (Environment.GetEnvironmentVariable("PET001_DEV_SQL_GO") != "enabled") throw new InvalidOperationException("Development SQL opt-in required.");
        Runtime = Environment.GetEnvironmentVariable("PET001_DEV_SQL") ?? throw new InvalidOperationException("Development runtime configuration missing.");
        Setup = Environment.GetEnvironmentVariable("PET001_DEV_SQL_SETUP") ?? throw new InvalidOperationException("Authorized Development setup connection missing.");
        foreach (var value in new[] { Runtime, Setup })
        {
            var b = new SqlConnectionStringBuilder(value);
            if (b.DataSource != "." || b.InitialCatalog != "PetHotel") throw new InvalidOperationException("Use actual local website Development database only.");
        }
        if (new SqlConnectionStringBuilder(Runtime).UserID != "pethotel_app") throw new InvalidOperationException("Runtime must use pethotel_app.");
        Evidence = Path.GetFullPath(Environment.GetEnvironmentVariable("PET001_DEV_EVIDENCE") ?? throw new InvalidOperationException("External evidence required."));
        if (!Evidence.StartsWith(@"D:\PetHotel\Dev\PET001-20261106\", StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("External task evidence path required.");
        Directory.CreateDirectory(Evidence);
        await using var seed = NewContext(Setup);
        await seed.Database.OpenConnectionAsync();
        var sql = (SqlConnection)seed.Database.GetDbConnection();
        using (var q = sql.CreateCommand())
        {
            q.CommandText = "SELECT COUNT(*) FROM sys.database_recovery_status WHERE database_id=DB_ID() AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7' AND CONVERT(nvarchar(128),SERVERPROPERTY('ComputerNamePhysicalNetBIOS'))=N'LAPTOP-OP60JBSA'";
            if (Convert.ToInt32(await q.ExecuteScalarAsync()) != 1) throw new InvalidOperationException("Development identity mismatch, stop before synthetic data.");
        }
        Assert.Equal(new[] { "20261027115638_InitialBootstrap", "20261031050445_GlobalSchemaBaselineV1_1", "20261105143630_AddUserAvatar", "20261107135354_AddPetPhotoAlbum" }, await seed.Database.GetAppliedMigrationsAsync());
        Assert.False(seed.Database.HasPendingModelChanges());
        await using (var runtime = await Fresh())
        {
            using var q = ((SqlConnection)runtime.Database.GetDbConnection()).CreateCommand();
            q.CommandText = "SELECT CASE WHEN ORIGINAL_LOGIN()=N'pethotel_app' AND USER_NAME()=N'pethotel_app' AND IS_SRVROLEMEMBER('sysadmin')=0 AND HAS_PERMS_BY_NAME(N'dbo.Pet',N'OBJECT',N'INSERT')=1 AND HAS_PERMS_BY_NAME(N'dbo.Pet',N'OBJECT',N'UPDATE')=1 AND HAS_PERMS_BY_NAME(N'dbo.EmergencyContact',N'OBJECT',N'INSERT')=1 AND HAS_PERMS_BY_NAME(N'dbo.EmergencyContact',N'OBJECT',N'UPDATE')=1 AND HAS_PERMS_BY_NAME(N'dbo.CustomerProfile',N'OBJECT',N'UPDATE')=1 AND HAS_PERMS_BY_NAME(N'dbo.AuditLog',N'OBJECT',N'INSERT')=1 THEN 1 ELSE 0 END";
            Assert.Equal(1, Convert.ToInt32(await q.ExecuteScalarAsync()));
        }
        var now = DateTime.UtcNow;
        await using var tx = await seed.Database.BeginTransactionAsync();
        ApplicationUser User(string role, string suffix)
        {
            var email = $"{RunTag}.{suffix}@example.invalid";
            var u = new ApplicationUser { Id=Guid.NewGuid(), Email=email, NormalizedEmail=email.ToUpperInvariant(), UserName=email, NormalizedUserName=email.ToUpperInvariant(), FullName="PET Development " + suffix, AccountStatus="ACTIVE", SecurityStamp=Guid.NewGuid().ToString("N"), ConcurrencyStamp=Guid.NewGuid().ToString("N"), CreatedAtUtc=now, UpdatedAtUtc=now, LockoutEnabled=true };
            u.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(u,Password);
            seed.Users.Add(u); Emails[suffix]=email;
            var roleId=seed.Roles.Single(r=>r.NormalizedName==role).Id;
            seed.UserRoles.Add(new IdentityUserRole<Guid>{UserId=u.Id,RoleId=roleId});
            return u;
        }
        var customer=User("CUSTOMER","customer"); var other=User("CUSTOMER","other"); var admin=User("ADMIN","admin"); var staff=User("STAFF","staff");
        PetActor Actor(ApplicationUser u,string role)=>new(u.Id,u.SecurityStamp!,role,RunTag,role=="CUSTOMER"?null:"PET Development synthetic support");
        Customer=Actor(customer,"CUSTOMER");Other=Actor(other,"CUSTOMER");Admin=Actor(admin,"ADMIN");Staff=Actor(staff,"STAFF");
        CustomerId=Guid.NewGuid();OtherId=Guid.NewGuid();
        seed.CustomerProfiles.AddRange(new CustomerProfile{Id=CustomerId,UserId=customer.Id,CreatedAtUtc=now,UpdatedAtUtc=now},new CustomerProfile{Id=OtherId,UserId=other.Id,CreatedAtUtc=now,UpdatedAtUtc=now});
        seed.StaffProfiles.Add(new StaffProfile{Id=Guid.NewGuid(),UserId=staff.Id,StaffCode=RunTag,CreatedByUserId=admin.Id,CreatedAtUtc=now,UpdatedAtUtc=now});
        var type=new RoomType{Id=Guid.NewGuid(),Code=RunTag,Name=RunTag,Slug=RunTag.ToLowerInvariant(),ShortSummary="Synthetic PET rule fixture",Description="Not a bookable product",TargetSpecies="DOG",MinWeightKg=0,MaxWeightKg=150,AreaSqm=10,IsPublished=false,CreatedAtUtc=now,UpdatedAtUtc=now};
        var room=new Room{Id=Guid.NewGuid(),RoomTypeId=type.Id,RoomCode=RunTag,IsActive=false,CreatedAtUtc=now,UpdatedAtUtc=now};
        seed.RoomTypes.Add(type);seed.Rooms.Add(room);
        var live=new List<Guid>();
        foreach(var status in new[]{"PENDING","CONFIRMED","CHECKED_IN","CHECKED_OUT"})
        {
            var pet=new Pet{Id=Guid.NewGuid(),CustomerId=CustomerId,PetCode=new PetCodeGenerator().Next(),Name=RunTag+"-"+status,NormalizedName=(RunTag+"-"+status).ToUpperInvariant(),Species="DOG",Sex="UNKNOWN",WeightKg=5,IsActive=true,CreatedAtUtc=now,UpdatedAtUtc=now};
            var booking=new Booking{Id=Guid.NewGuid(),CustomerId=CustomerId,BookingCode=new PetCodeGenerator().Next(),CheckInDate=DateOnly.FromDateTime(now),CheckOutDate=DateOnly.FromDateTime(now).AddDays(1),BookingStatus=status,ReviewedByUserId=staff.Id,SubmittedAtUtc=now,UpdatedAtUtc=now};
            var item=new BookingPetItem{Id=Guid.NewGuid(),BookingId=booking.Id,CustomerId=CustomerId,PetId=pet.Id,RequestedRoomTypeId=type.Id,PetSpeciesSnapshot="DOG",PetWeightKgSnapshot=5,QuotedBaseNightlyRate=100000};
            seed.Pets.Add(pet);seed.Bookings.Add(booking);seed.BookingPetItems.Add(item);live.Add(pet.Id);
            if(status is "CHECKED_IN" or "CHECKED_OUT") seed.StayRecords.Add(new StayRecord{Id=Guid.NewGuid(),BookingPetItemId=item.Id,AssignedRoomId=room.Id,StayStatus=status,CheckedInByUserId=staff.Id,CheckedInAtUtc=now,CheckInWeightKg=5,VaccineVerificationSummarySnapshot="Synthetic",IntakeHealthConditionNote="Synthetic",HandedOverByPersonName="Synthetic",CheckedOutAtUtc=status=="CHECKED_OUT"?now:null,SettlementConfirmedAtCheckout=false});
        }
        var supportPet=new Pet{Id=Guid.NewGuid(),CustomerId=CustomerId,PetCode=new PetCodeGenerator().Next(),Name=RunTag+"-support",NormalizedName=(RunTag+"-support").ToUpperInvariant(),Species="DOG",Sex="UNKNOWN",WeightKg=5,IsActive=true,CreatedAtUtc=now,UpdatedAtUtc=now};
        var ticket=new SupportRequest{Id=Guid.NewGuid(),TicketCode=RunTag,CustomerId=CustomerId,AssignedStaffUserId=staff.Id,ContactName="Synthetic",ContactPhone="0900000001",PreferredChannel="PHONE_CALL",SourceContext="CONTACT_PAGE",TopicSummary=RunTag,CreatedAtUtc=now};
        seed.Pets.Add(supportPet);seed.SupportRequests.Add(ticket);
        await seed.SaveChangesAsync();await tx.CommitAsync();
        Receipt=new(live.ToArray(),ticket.Id,supportPet.Id);
        await File.AppendAllTextAsync(Path.Combine(Evidence,"synthetic-ids.jsonl"),JsonSerializer.Serialize(new{RunTag,Customer=customer.Id,Other=other.Id,Admin=admin.Id,Staff=staff.Id,CustomerId,OtherId,Receipt,RoomType=type.Id,Room=room.Id})+Environment.NewLine);
        var services=new ServiceCollection();services.AddLogging();services.AddSingleton<TimeProvider>(TimeProvider.System);services.AddSingleton<IPetCodeGenerator>(Codes);services.AddSingleton<IPetCommitObserver>(Observer);
        services.AddDbContext<AppDbContext>(o=>o.UseSqlServer(Runtime,s=>s.CommandTimeout(15)));
        services.AddScoped<SqlPetService>();services.AddScoped<IPetProfileService>(s=>s.GetRequiredService<SqlPetService>());services.AddScoped<IEmergencyContactService>(s=>s.GetRequiredService<SqlPetService>());services.AddScoped<IPetSupportService>(s=>s.GetRequiredService<SqlPetService>());
        Provider=services.BuildServiceProvider();
    }
    private static AppDbContext NewContext(string connection)=>new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection,s=>s.CommandTimeout(15)).Options);
    public async Task<AppDbContext> Fresh(){var db=NewContext(Runtime);await db.Database.OpenConnectionAsync();return db;}
    public async Task<PetData> NewPet(PetActor? actor=null,Guid? contact=null)
    {
        actor??=Customer;var list=await Contacts.ListContacts(actor);Assert.Equal(200,list.Status);
        var result=await Pets.Create(actor,new(RunTag,"DOG","UNKNOWN",5.25m,PreferredContactId:contact),list.Data!.Version);Assert.Equal(200,result.Status);
        await File.AppendAllTextAsync(Path.Combine(Evidence,"synthetic-ids.jsonl"),JsonSerializer.Serialize(new{RunTag,Pet=result.Data!.Id,Owner=result.Data.OwnerId})+Environment.NewLine);return result.Data;
    }
    public async Task<ContactData> NewContact(PetActor? actor=null)
    {
        actor??=Customer;var list=await Contacts.ListContacts(actor);Assert.Equal(200,list.Status);var before=list.Data!.Items.Select(c=>c.Id).ToHashSet();
        var result=await Contacts.CreateContact(actor,new(RunTag,"Synthetic","0900000001"),list.Data.Version);Assert.Equal(200,result.Status);return Assert.Single(result.Data!.Items,c=>!before.Contains(c.Id));
    }
    public async Task ChangeOwnedWorkState(bool closeTicket=false,bool reconcileStay=false)
    {
        await using var db=NewContext(Setup);
        if(closeTicket)
        {
            var ticket=await db.SupportRequests.SingleAsync(s=>s.Id==Receipt.AssignedSupportId&&s.CustomerId==CustomerId&&s.TopicSummary==RunTag);
            ticket.Status="CLOSED";ticket.ResolvedAtUtc=DateTime.UtcNow;
        }
        if(reconcileStay)
        {
            var rows=await (from s in db.StayRecords join i in db.BookingPetItems on s.BookingPetItemId equals i.Id join p in db.Pets on i.PetId equals p.Id where p.CustomerId==CustomerId&&p.Name==RunTag+"-CHECKED_OUT"&&s.StayStatus=="CHECKED_OUT" select s).ToArrayAsync();
            Assert.Single(rows);rows[0].SettlementConfirmedAtCheckout=true;
        }
        await db.SaveChangesAsync();
    }
    public async Task DeactivateOwnCustomer()
    {
        await using var db=NewContext(Setup);
        var user=await db.Users.SingleAsync(u=>u.Id==Customer.UserId&&u.Email==Emails["customer"]);
        user.AccountStatus="DEACTIVATED";user.DeactivatedAtUtc=DateTime.UtcNow;user.UpdatedAtUtc=DateTime.UtcNow;user.SecurityStamp=Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync();
    }
    public async ValueTask DisposeAsync(){if(Provider is not null)await Provider.DisposeAsync();}
}
