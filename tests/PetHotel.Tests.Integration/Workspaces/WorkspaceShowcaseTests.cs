using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Identity;

namespace PetHotel.Tests.Integration.Workspaces;

public sealed class WorkspaceShowcaseFactAttribute:FactAttribute
{
    public WorkspaceShowcaseFactAttribute(){if(Environment.GetEnvironmentVariable("MYPET_PREPARE_WORKSPACE_SHOWCASE")!="enabled")Skip="Explicit Human-requested Development showcase preparation only.";}
}
public sealed class WorkspaceShowcaseTests
{
    [WorkspaceShowcaseFact]
    public async Task PrepareIdentifiableDevelopmentShowcaseWithoutChangingExistingAccounts()
    {
        const string tag="UXDEMO-20261107";
        var connection=Environment.GetEnvironmentVariable("PET001_DEV_SQL_SETUP")??throw new InvalidOperationException("Authorized setup required.");
        await using var db=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
        await db.Database.OpenConnectionAsync();
        using(var q=db.Database.GetDbConnection().CreateCommand())
        {
            q.CommandText="SELECT COUNT(*) FROM sys.database_recovery_status WHERE database_id=DB_ID() AND DB_NAME()=N'PetHotel' AND database_guid='53a98005-ef14-4f87-b41d-4aab688ae9d7'";
            Assert.Equal(1,Convert.ToInt32(await q.ExecuteScalarAsync()));
        }
        if(await db.AuditLogs.AnyAsync(a=>a.ActionCode=="DEV_WORKSPACE_SHOWCASE_PREPARED"&&a.CorrelationId==tag))return;
        Assert.False(await db.Pets.AnyAsync(p=>p.MicrochipNumber!=null&&p.MicrochipNumber.StartsWith(tag)),"Existing partial showcase must be inspected rather than overwritten.");
        var now=DateTime.UtcNow;
        var accounts=await(from u in db.Users join ur in db.UserRoles on u.Id equals ur.UserId join r in db.Roles on ur.RoleId equals r.Id where u.AccountStatus=="ACTIVE"&&u.NormalizedEmail!=null&&!u.NormalizedEmail.EndsWith("@EXAMPLE.INVALID") select new{User=u,Role=r.NormalizedName}).ToArrayAsync();
        var customer=accounts.Where(a=>a.Role=="CUSTOMER").OrderBy(a=>a.User.CreatedAtUtc).First().User;
        var staff=accounts.Where(a=>a.Role=="STAFF").OrderBy(a=>a.User.CreatedAtUtc).First().User;
        var owner=await db.CustomerProfiles.SingleAsync(p=>p.UserId==customer.Id);
        var ownerIds=new List<Guid>{owner.Id};var newUserIds=new List<Guid>();var petIds=new List<Guid>();
        await using var tx=await db.Database.BeginTransactionAsync();
        var customerRole=await db.Roles.Where(r=>r.NormalizedName=="CUSTOMER").Select(r=>r.Id).SingleAsync();
        foreach(var (name,i) in new[]{("Mai Anh",0),("Minh Châu",1),("Hoàng Nam",2),("Bảo Ngọc",3),("Gia Hân",4),("Đức An",5)})
        {
            var email=$"mypetux-{i}@example.invalid";
            var u=new ApplicationUser{Id=Guid.NewGuid(),Email=email,NormalizedEmail=email.ToUpperInvariant(),UserName=email,NormalizedUserName=email.ToUpperInvariant(),FullName=name+" (minh họa)",AccountStatus="ACTIVE",SecurityStamp=Guid.NewGuid().ToString("N"),ConcurrencyStamp=Guid.NewGuid().ToString("N"),CreatedAtUtc=now.AddDays(-i*2),UpdatedAtUtc=now,LockoutEnabled=true};
            u.PasswordHash=new PasswordHasher<ApplicationUser>().HashPassword(u,Convert.ToHexString(RandomNumberGenerator.GetBytes(32))+"a!");
            db.Users.Add(u);db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=u.Id,RoleId=customerRole});
            var p=new CustomerProfile{Id=Guid.NewGuid(),UserId=u.Id,CreatedAtUtc=u.CreatedAtUtc,UpdatedAtUtc=now};db.CustomerProfiles.Add(p);ownerIds.Add(p.Id);newUserIds.Add(u.Id);
        }
        var pets=new List<Pet>();var contacts=new List<EmergencyContact>();
        var names=new[]{"Mây","Bông","Leo","Đậu","Mochi","Sữa","Kem","Milo","Miu","Sushi","Bơ","Nắng"};
        for(var i=0;i<names.Length;i++)
        {
            var id=ownerIds[i<3?0:1+(i-3)%6];
            var contact=new EmergencyContact{Id=Guid.NewGuid(),CustomerId=id,FullName="Người thân (minh họa)",Relationship="Gia đình",PhoneNumber="090000010"+(i%10),PriorityOrder=i+1,IsActive=true,CreatedAtUtc=now,UpdatedAtUtc=now,Notes=tag};
            contacts.Add(contact);db.EmergencyContacts.Add(contact);
            var pet=new Pet{Id=Guid.NewGuid(),CustomerId=id,PetCode=new PetCodeGenerator().Next(),Name=names[i],NormalizedName=names[i].ToUpperInvariant(),Species=i%3==1?"CAT":"DOG",Sex=i%2==0?"FEMALE":"MALE",WeightKg=3.5m+i*1.25m,Breed=i%3==1?"Mèo Anh lông ngắn":"Corgi",EstimatedAgeMonths=12+i*2,CoatColor=i%2==0?"Vàng trắng":"Trắng xám",MicrochipNumber=tag+"-"+i,PreferredEmergencyContactId=i%4==1?null:contact.Id,IsActive=true,CreatedAtUtc=now.AddDays(-i),UpdatedAtUtc=now};
            pets.Add(pet);db.Pets.Add(pet);petIds.Add(pet.Id);
        }
        var type=new RoomType{Id=Guid.NewGuid(),Code=tag,Name="Phòng vườn (minh họa)",Slug=tag.ToLowerInvariant(),ShortSummary="Dữ liệu minh họa Development",Description=tag,TargetSpecies="DOG",MinWeightKg=0,MaxWeightKg=150,AreaSqm=12,IsPublished=false,IsActive=true,CreatedAtUtc=now,UpdatedAtUtc=now};db.RoomTypes.Add(type);
        for(var i=0;i<3;i++)
        {
            var pet=pets[i==0?0:i==1?3:5];var room=new Room{Id=Guid.NewGuid(),RoomTypeId=type.Id,RoomCode=tag+"-"+i,IsActive=true,CreatedAtUtc=now,UpdatedAtUtc=now};db.Rooms.Add(room);
            var booking=new Booking{Id=Guid.NewGuid(),CustomerId=pet.CustomerId,BookingCode=new PetCodeGenerator().Next(),CheckInDate=DateOnly.FromDateTime(now),CheckOutDate=DateOnly.FromDateTime(now).AddDays(2),BookingStatus=i<2?"CHECKED_IN":"CONFIRMED",ReviewedByUserId=staff.Id,SubmittedAtUtc=now.AddHours(-4-i),UpdatedAtUtc=now,CustomerNote=tag};db.Bookings.Add(booking);
            var item=new BookingPetItem{Id=Guid.NewGuid(),BookingId=booking.Id,CustomerId=pet.CustomerId,PetId=pet.Id,RequestedRoomTypeId=type.Id,PetSpeciesSnapshot=pet.Species,PetWeightKgSnapshot=pet.WeightKg,QuotedBaseNightlyRate=200000};db.BookingPetItems.Add(item);
            if(i<2)db.StayRecords.Add(new StayRecord{Id=Guid.NewGuid(),BookingPetItemId=item.Id,AssignedRoomId=room.Id,StayStatus="CHECKED_IN",CheckedInAtUtc=now.AddHours(-2),CheckedInByUserId=staff.Id,CheckInWeightKg=pet.WeightKg,VaccineVerificationSummarySnapshot="Minh họa Development",IntakeHealthConditionNote=tag,HandedOverByPersonName="Người gửi (minh họa)"});
        }
        foreach(var id in new[]{owner.Id,ownerIds[2],ownerIds[3]})db.SupportRequests.Add(new SupportRequest{Id=Guid.NewGuid(),TicketCode=new PetCodeGenerator().Next(),CustomerId=id,AssignedStaffUserId=staff.Id,ContactName="Khách (minh họa)",ContactPhone="0900000100",PreferredChannel="PHONE_CALL",SourceContext="CONTACT_PAGE",TopicSummary=tag,Status="OPEN",CreatedAtUtc=now.AddMinutes(-30)});
        owner.UpdatedAtUtc=now;
        db.AuditLogs.Add(new AuditLog{ActorType="SYSTEM",ActionCode="DEV_WORKSPACE_SHOWCASE_PREPARED",EntityType="DevelopmentDataset",EntityId=tag,Summary="Prepared identifiable synthetic workspace examples at Human request; existing account fields unchanged.",Reason="Minh họa UX Development",CorrelationId=tag,OccurredAtUtc=now});
        await db.SaveChangesAsync();await tx.CommitAsync();
        var output=Environment.GetEnvironmentVariable("MYPET_WORKSPACE_EVIDENCE")??@"D:\PetHotel\Dev\WorkspaceUX-20261107";
        Directory.CreateDirectory(output);await File.WriteAllTextAsync(Path.Combine(output,"showcase-owned-ids.json"),JsonSerializer.Serialize(new{Tag=tag,NewUsers=newUserIds,PetIds=petIds,CanonicalOwnerId=owner.Id,AssignedStaffUserId=staff.Id,RoomTypeId=type.Id,Contacts=contacts.Select(c=>c.Id),RetainForHumanVisualUat=true,NoCredentials=true}));
    }
}
