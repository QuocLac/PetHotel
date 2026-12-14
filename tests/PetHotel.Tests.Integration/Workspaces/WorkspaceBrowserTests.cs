using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Tests.Integration.Pets;

namespace PetHotel.Tests.Integration.Workspaces;

[Collection("PET001 Development SQL")]
public sealed class WorkspaceBrowserTests
{
    [PetDevelopmentWebFact]
    public async Task RealSqlRoleWorkspacesAndAssignedPetNavigationForPlaywright()
    {
        var root=Environment.GetEnvironmentVariable("MYPET_WORKSPACE_BROWSER_OUTPUT")??throw new InvalidOperationException("Fresh external UI evidence required.");
        root=Path.GetFullPath(root);
        if(!root.StartsWith(@"D:\PetHotel\Dev\WorkspaceUX-20261107\",StringComparison.OrdinalIgnoreCase)||File.Exists(Path.Combine(root,"complete.txt")))throw new InvalidOperationException("Fresh task-owned browser session required.");
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        await using(var setup=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(Environment.GetEnvironmentVariable("PET001_DEV_SQL_SETUP")!).Options))
        {
            var names=new Dictionary<Guid,string>{{f.Customer.UserId,"Mai Anh"},{f.Other.UserId,"Khách khác"},{f.Staff.UserId,"Hà Minh"},{f.Admin.UserId,"Quản trị MyPet"}};
            foreach(var pair in names){var u=await setup.Users.SingleAsync(u=>u.Id==pair.Key&&u.Email!=null&&u.Email.StartsWith(f.RunTag));u.FullName=pair.Value;}
            var rows=await setup.Pets.Where(p=>p.CustomerId==f.CustomerId).OrderBy(p=>p.Name).ToArrayAsync();
            var petNames=new[]{"Mây","Bông","Leo","Milo","Nắng"};for(var i=0;i<rows.Length;i++){rows[i].Name=petNames[i%petNames.Length];rows[i].NormalizedName=rows[i].Name.ToUpperInvariant();}
            await setup.SaveChangesAsync();
        }
        var contact=await f.NewContact();var support=await f.Pets.Detail(f.Customer,f.Receipt.AssignedSupportPetId!.Value);var contacts=await f.Contacts.ListContacts(f.Customer);
        Assert.Equal(200,(await f.Contacts.Preferred(f.Customer,support.Data!.Pet.Id,contact.Id,support.Data.Pet.Version,contacts.Data!.Version)).Status);
        var foreign=await f.NewPet(f.Other);
        await using var host=new PetDevelopmentHost(f.Runtime);host.UseKestrel(0);host.StartServer();
        Directory.CreateDirectory(Path.Combine(root,"private"));
        await File.WriteAllTextAsync(Path.Combine(root,"private","session.json"),JsonSerializer.Serialize(new{mode="REAL_DEVELOPMENT_SQL",endpoint=host.ClientOptions.BaseAddress.AbsoluteUri,f.Emails,f.Password,f.RunTag,petId=support.Data.Pet.Id,foreignPetId=foreign.Id,workId=f.Receipt.AssignedSupportId,customerId=f.CustomerId}));
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(25));
        while(!File.Exists(Path.Combine(root,"complete.txt")))await Task.Delay(500,timeout.Token);
        Assert.Equal("PASS",(await File.ReadAllTextAsync(Path.Combine(root,"complete.txt"))).Trim());
        var result=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"result.json")));
        Assert.False(result.RootElement.TryGetProperty("error",out _));
        Assert.All(result.RootElement.GetProperty("checks").EnumerateArray(),check=>Assert.True(check.GetProperty("pass").GetBoolean(),check.GetProperty("id").GetString()));
        await using var db=await f.Fresh();
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.ActorUserId==f.Staff.UserId&&a.ActionCode=="PET_ASSIGNED_WORK_LIST_VIEWED"));
        Assert.Equal("0900000098",await db.EmergencyContacts.Where(c=>c.Id==contact.Id&&c.CustomerId==f.CustomerId).Select(c=>c.PhoneNumber).SingleAsync());
        Assert.Equal(f.OtherId,await db.Pets.Where(p=>p.Id==foreign.Id).Select(p=>p.CustomerId).SingleAsync());
        var created=result.RootElement.GetProperty("createdPetId").GetGuid();var contactId=result.RootElement.GetProperty("createdContactId").GetGuid();
        var saved=await db.Pets.AsNoTracking().SingleAsync(p=>p.Id==created&&p.CustomerId==f.CustomerId);
        Assert.True(saved.IsActive);Assert.Equal("Mây — cập nhật hỗ trợ",saved.Name);Assert.Equal(contactId,saved.PreferredEmergencyContactId);Assert.Equal(4.5m,saved.WeightKg);
        Assert.True(await db.EmergencyContacts.AnyAsync(c=>c.Id==contactId&&c.CustomerId==f.CustomerId&&c.IsActive));
        Assert.True(await db.AuditLogs.AnyAsync(a=>a.ActorUserId==f.Admin.UserId&&a.EntityId==created.ToString()&&a.ActionCode=="PET_UPDATED"&&a.Reason!=null));
        await File.WriteAllTextAsync(Path.Combine(root,"fresh-sql.json"),JsonSerializer.Serialize(new{Result="PASS",Target="./PetHotel",Runtime="pethotel_app",OwnAssignmentsAudited=true,ForeignOwnershipRetained=true,StaffPhoneCorrectionPersisted=true,CrudPreferenceAndAdminAuditPersisted=true,PetId=created,ContactId=contactId,f.RunTag}));
    }
}
