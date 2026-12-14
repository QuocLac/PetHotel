using Microsoft.EntityFrameworkCore;
using PetHotel.Infrastructure.Application.Pets;

namespace PetHotel.Tests.Integration.Pets;

[Collection("PET001 Development SQL")]
public sealed class PetDevelopmentSqlTests
{
    [PetDevelopmentFact]
    public async Task DevelopmentSqlLiveReplacementWorkLinksAndTerminalHistoryPersistSafely()
    {
        await using var f=new PetDevelopmentFixture();await f.Initialize();
        var a=await f.NewContact();var b=await f.NewContact();var live=f.Receipt.OwnedLivePetIds;
        var detail=await f.Pets.Detail(f.Customer,live[0]);var list=await f.Contacts.ListContacts(f.Customer);
        Assert.Equal(200,(await f.Contacts.Preferred(f.Customer,live[0],a.Id,detail.Data!.Pet.Version,list.Data!.Version)).Status);
        list=await f.Contacts.ListContacts(f.Customer);
        Assert.Equal(422,(await f.Contacts.ContactState(f.Customer,a.Id,false,null,list.Data!.Version)).Status);
        var replaced=await f.Contacts.ContactState(f.Admin,a.Id,false,b.Id,list.Data.Version,f.CustomerId);Assert.Equal(200,replaced.Status);
        await using(var db=await f.Fresh())
        {
            Assert.Equal(b.Id,await db.Pets.Where(p=>p.Id==live[0]).Select(p=>p.PreferredEmergencyContactId).SingleAsync());
            Assert.False(await db.EmergencyContacts.Where(c=>c.Id==a.Id).Select(c=>c.IsActive).SingleAsync());
        }
        var stayDetail=await f.Pets.Detail(f.Customer,live[2]);
        Assert.Equal(422,(await f.Pets.Update(f.Customer,live[2],new("Forbidden material edit","DOG","UNKNOWN",6m),stayDetail.Data!.Pet.Version)).Status);
        await using(var db=await f.Fresh())
        {
            var booking=await db.BookingPetItems.Where(i=>i.PetId==live[1]).Select(i=>i.BookingId).SingleAsync();
            var code=await db.Pets.Where(p=>p.Id==live[1]).Select(p=>p.PetCode).SingleAsync();
            Assert.Equal(200,(await f.Support.Lookup(f.Staff,code,new("BOOKING",booking))).Status);
            var stay=await db.StayRecords.Join(db.BookingPetItems,s=>s.BookingPetItemId,i=>i.Id,(s,i)=>new{s,i}).Where(x=>x.i.PetId==live[2]).Select(x=>x.s.Id).SingleAsync();
            code=await db.Pets.Where(p=>p.Id==live[2]).Select(p=>p.PetCode).SingleAsync();
            Assert.Equal(200,(await f.Support.Lookup(f.Staff,code,new("STAY",stay))).Status);
        }
        var supportId=f.Receipt.AssignedSupportPetId!.Value;
        detail=await f.Pets.Detail(f.Customer,supportId);list=await f.Contacts.ListContacts(f.Customer);
        Assert.Equal(200,(await f.Contacts.Preferred(f.Customer,supportId,b.Id,detail.Data!.Pet.Version,list.Data!.Version)).Status);
        detail=await f.Pets.Detail(f.Customer,supportId);
        var link=new WorkLink("SUPPORT",f.Receipt.AssignedSupportId);
        var version=await f.Support.StaffContactVersion(f.Staff,supportId,detail.Data!.Pet.PetCode,link);
        Assert.Equal(200,(await f.Support.CorrectPhone(f.Staff,supportId,detail.Data.Pet.PetCode,link,"0900000099",null,detail.Data.Pet.Version,version.Data!.Version)).Status);
        await using(var db=await f.Fresh())Assert.Equal("0900000099",await db.EmergencyContacts.Where(c=>c.Id==b.Id).Select(c=>c.PhoneNumber).SingleAsync());
        await f.ChangeOwnedWorkState(closeTicket:true);
        Assert.Equal(404,(await f.Support.Lookup(f.Staff,detail.Data.Pet.PetCode,link)).Status);
        string before;
        await using(var db=await f.Fresh())before=System.Text.Json.JsonSerializer.Serialize(await db.BookingPetItems.AsNoTracking().Where(i=>i.PetId==live[3]).OrderBy(i=>i.Id).ToArrayAsync());
        await f.ChangeOwnedWorkState(reconcileStay:true);
        detail=await f.Pets.Detail(f.Customer,live[3]);
        var archived=await f.Pets.State(f.Customer,live[3],false,detail.Data!.Pet.Version);Assert.Equal(200,archived.Status);
        Assert.Equal(200,(await f.Pets.State(f.Customer,live[3],true,archived.Data!.Version)).Status);
        await using(var db=await f.Fresh())Assert.Equal(before,System.Text.Json.JsonSerializer.Serialize(await db.BookingPetItems.AsNoTracking().Where(i=>i.PetId==live[3]).OrderBy(i=>i.Id).ToArrayAsync()));
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlCreateOwnershipValidationAndOptionalFieldsPersistExactly()
    {
        await using var f = new PetDevelopmentFixture(); await f.Initialize();
        var pet = await f.NewPet();
        await using (var db = await f.Fresh())
        {
            var row = await db.Pets.AsNoTracking().SingleAsync(p => p.Id == pet.Id);
            Assert.Equal(f.CustomerId, row.CustomerId); Assert.Equal(5.25m, row.WeightKg);
            Assert.Null(row.PreferredEmergencyContactId); Assert.True(PetRules.Code(row.PetCode));
            Assert.Equal(1, await db.AuditLogs.CountAsync(a => a.CorrelationId == f.RunTag && a.EntityId == pet.Id.ToString() && a.ActionCode == "PET_CREATED"));
        }
        Assert.Equal(404, (await f.Pets.Detail(f.Other, pet.Id)).Status);
        Assert.Equal(403, (await f.Pets.Detail(f.Customer with { Stamp = "revoked" }, pet.Id)).Status);
        var invalid = await f.Pets.Update(f.Customer, pet.Id, new("", "BIRD", "OTHER", 0m), pet.Version);
        Assert.Equal(422, invalid.Status);
        var input = new PetInput("Bé Mây có dấu", "CAT", "FEMALE", 4.25m, "Mèo ta", true, new(2025, 1, 2), null, "Tam thể", "CHIP-PET001");
        var update = await f.Pets.Update(f.Customer, pet.Id, input, pet.Version); Assert.Equal(200, update.Status);
        await using var fresh = await f.Fresh(); var saved = await fresh.Pets.AsNoTracking().SingleAsync(p => p.Id == pet.Id);
        Assert.Equal("Bé Mây có dấu", saved.Name); Assert.Equal("CAT", saved.Species); Assert.Equal(4.25m, saved.WeightKg);
        Assert.Equal("Mèo ta", saved.Breed); Assert.Equal(new DateOnly(2025,1,2), saved.BirthDate); Assert.Null(saved.EstimatedAgeMonths);
        Assert.Equal("Tam thể", saved.CoatColor); Assert.Equal("CHIP-PET001", saved.MicrochipNumber); Assert.Equal(f.CustomerId, saved.CustomerId);
        Assert.Equal(2, await fresh.AuditLogs.CountAsync(a => a.CorrelationId == f.RunTag && a.EntityId == pet.Id.ToString()));
    }
    [PetDevelopmentFact]
    public async Task SqlIssuesDistinctStableCodes()
    {
        await using var f = new PetDevelopmentFixture(); await f.Initialize(); var first=await f.NewPet();
        var second = await f.NewPet();
        Assert.NotEqual(first.PetCode, second.PetCode);
        Assert.Matches("^PET-[0-9]{4}-[0-9]{4,}$", first.PetCode);
        Assert.Matches("^PET-[0-9]{4}-[0-9]{4,}$", second.PetCode);
        await using var db=await f.Fresh();
        Assert.Equal(2,await db.Pets.CountAsync(p=>p.CustomerId==f.CustomerId&&p.Name==f.RunTag));
        Assert.Equal(2,await db.AuditLogs.CountAsync(a=>a.CorrelationId==f.RunTag&&a.ActionCode=="PET_CREATED"));
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlContactStatePreferenceAndReorderAreOwnerScopedAndAtomic()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize();
        var a=await f.NewContact(); var b=await f.NewContact(); var foreign=await f.NewContact(f.Other);
        var pet=await f.NewPet(contact:a.Id);
        var list=await f.Contacts.ListContacts(f.Customer);
        Assert.Equal(422,(await f.Contacts.Preferred(f.Customer,pet.Id,foreign.Id,pet.Version,list.Data!.Version)).Status);
        Assert.Equal(422,(await f.Contacts.Preferred(f.Customer,pet.Id,Guid.NewGuid(),pet.Version,list.Data.Version)).Status);
        Assert.Equal(404,(await f.Contacts.UpdateContact(f.Customer,foreign.Id,new("No","No","0900000001"),list.Data.Version)).Status);
        var order=list.Data.Items.Where(c=>c.IsActive).Select(c=>c.Id).Reverse().ToArray();
        var sorted=await f.Contacts.Reorder(f.Customer,order,list.Data.Version); Assert.Equal(200,sorted.Status);
        Assert.Equal(Enumerable.Range(1,order.Length),sorted.Data!.Items.Where(c=>c.IsActive).Select(c=>c.PriorityOrder));
        var deactivated=await f.Contacts.ContactState(f.Customer,a.Id,false,null,sorted.Data.Version); Assert.Equal(200,deactivated.Status);
        await using(var db=await f.Fresh())
        { Assert.Null(await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.PreferredEmergencyContactId).SingleAsync()); Assert.False(await db.EmergencyContacts.Where(c=>c.Id==a.Id).Select(c=>c.IsActive).SingleAsync()); }
        var current=await f.Pets.Detail(f.Customer,pet.Id);
        Assert.Equal(422,(await f.Contacts.Preferred(f.Customer,pet.Id,a.Id,current.Data!.Pet.Version,deactivated.Data!.Version)).Status);
        var reactivated=await f.Contacts.ContactState(f.Customer,a.Id,true,null,deactivated.Data.Version); Assert.Equal(200,reactivated.Status);
        await using var fresh=await f.Fresh();
        Assert.Null(await fresh.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.PreferredEmergencyContactId).SingleAsync());
        Assert.Equal(f.OtherId,await fresh.EmergencyContacts.Where(c=>c.Id==foreign.Id).Select(c=>c.CustomerId).SingleAsync());
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlFailureAfterFlushRollsBackPetContactsAndSuccessAudit()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize();
        var contact=await f.NewContact(); var pet=await f.NewPet(contact:contact.Id);
        var list=await f.Contacts.ListContacts(f.Customer);
        long before;
        await using(var db=await f.Fresh()) before=await db.AuditLogs.CountAsync(a=>a.CorrelationId==f.RunTag);
        f.Observer.FailAfterFlush=true;
        Assert.Equal(503,(await f.Contacts.ContactState(f.Customer,contact.Id,false,null,list.Data!.Version)).Status);
        await using(var db=await f.Fresh())
        {
            Assert.True(await db.EmergencyContacts.Where(c=>c.Id==contact.Id).Select(c=>c.IsActive).SingleAsync());
            Assert.Equal(contact.Id,await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.PreferredEmergencyContactId).SingleAsync());
            Assert.Equal(before,await db.AuditLogs.CountAsync(a=>a.CorrelationId==f.RunTag));
            Assert.True(PetRules.SameVersion(pet.Version,await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.RowVersion).SingleAsync()));
        }
        Assert.Equal(503,(await f.Pets.Update(f.Customer,pet.Id,new("Uncommitted","DOG","UNKNOWN",1m),pet.Version)).Status);
        await using var fresh=await f.Fresh();
        Assert.Equal(f.RunTag,await fresh.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.Name).SingleAsync());
        Assert.Equal(before,await fresh.AuditLogs.CountAsync(a=>a.CorrelationId==f.RunTag));
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlPetAndContactStaleVersionsLoseSafelyInBothCommitOrders()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize();
        foreach(var reversed in new[]{false,true})
        {
            var pet=await f.NewPet(); var winner=reversed?"Second editor":"First editor";
            var first=await f.Pets.Update(reversed?f.Admin:f.Customer,pet.Id,new(winner,"DOG","UNKNOWN",8m),pet.Version,reversed?f.CustomerId:null); Assert.Equal(200,first.Status);
            var loser=await f.Pets.Update(reversed?f.Customer:f.Admin,pet.Id,new("Stale loser","DOG","UNKNOWN",7m),pet.Version,reversed?null:f.CustomerId); Assert.Equal(409,loser.Status);
            await using var db=await f.Fresh(); Assert.Equal(winner,await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.Name).SingleAsync());
            var list=await f.Contacts.ListContacts(f.Customer);
            var a=await f.Contacts.CreateContact(f.Customer,new(winner,"Synthetic","0900000001"),list.Data!.Version); Assert.Equal(200,a.Status);
            Assert.Equal(409,(await f.Contacts.CreateContact(f.Customer,new("Stale","Synthetic","0900000001"),list.Data.Version)).Status);
        }
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlConcurrentPetContactDeactivationRacesNeverCommitInactivePreference()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize();
        foreach(var contactFirst in new[]{true,false})
        {
            var c=await f.NewContact(); var pet=await f.NewPet(); var list=await f.Contacts.ListContacts(f.Customer);
            var flushed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var held=false;
            f.Observer.AfterFlushHook=()=>{if(held)return Task.CompletedTask;held=true;flushed.TrySetResult();return release.Task;};
            async Task<int> Prefer()=> (await f.Contacts.Preferred(f.Admin,pet.Id,c.Id,pet.Version,list.Data!.Version,f.CustomerId)).Status;
            async Task<int> Disable()=> (await f.Contacts.ContactState(f.Customer,c.Id,false,null,list.Data!.Version)).Status;
            var a=contactFirst?Disable():Prefer();
            await flushed.Task.WaitAsync(TimeSpan.FromSeconds(45));
            var b=contactFirst?Prefer():Disable();
            try { await Task.WhenAny(b,Task.Delay(150)); Assert.False(b.IsCompleted,"Different actors must serialize on the same owner before the first commit."); }
            finally { release.TrySetResult(); }
            var results=await Task.WhenAll(a,b).WaitAsync(TimeSpan.FromSeconds(45));
            f.Observer.AfterFlushHook=null;
            Assert.Contains(200,results); Assert.All(results,x=>Assert.Contains(x,new[]{200,409,422}));
            await using var db=await f.Fresh();
            var row=await db.Pets.AsNoTracking().SingleAsync(p=>p.Id==pet.Id);
            Assert.False(row.PreferredEmergencyContactId is not null&&!await db.EmergencyContacts.AnyAsync(x=>x.Id==row.PreferredEmergencyContactId&&x.CustomerId==row.CustomerId&&x.IsActive));
        }
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlArchiveRestoreAndLiveObligationsDoNotRewriteSnapshots()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize(); var pet=await f.NewPet();
        var archived=await f.Pets.State(f.Customer,pet.Id,false,pet.Version); Assert.Equal(200,archived.Status);
        Assert.Equal(422,(await f.Pets.Update(f.Customer,pet.Id,new("Forbidden","DOG","UNKNOWN",8m),archived.Data!.Version)).Status);
        var restored=await f.Pets.State(f.Customer,pet.Id,true,archived.Data.Version); Assert.Equal(200,restored.Status);
        Assert.Equal("MISSING_CONTACT",restored.Data!.Readiness);
        Assert.NotEmpty(f.Receipt.OwnedLivePetIds);
        foreach(var id in f.Receipt.OwnedLivePetIds)
        {
            var detail=await f.Pets.Detail(f.Admin,id,f.CustomerId); Assert.Equal(200,detail.Status);
            await using var before=await f.Fresh();
            var snapshot=await before.BookingPetItems.Where(i=>i.PetId==id).Select(i=>new{i.Id,i.PetSpeciesSnapshot,i.PetWeightKgSnapshot,i.QuotedBaseNightlyRate}).ToArrayAsync();
            Assert.Equal(422,(await f.Pets.State(f.Admin,id,false,detail.Data!.Pet.Version,f.CustomerId)).Status);
            await using var after=await f.Fresh();
            Assert.Equal(snapshot,await after.BookingPetItems.Where(i=>i.PetId==id).Select(i=>new{i.Id,i.PetSpeciesSnapshot,i.PetWeightKgSnapshot,i.QuotedBaseNightlyRate}).ToArrayAsync());
        }
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlStaffNeedsCurrentAssignmentAndCannotUseForeignOrWildcardContext()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize();
        Assert.NotNull(f.Receipt.AssignedSupportPetId); Assert.NotNull(f.Receipt.AssignedSupportId);
        var id=f.Receipt.AssignedSupportPetId!.Value;
        await using var db=await f.Fresh(); var code=await db.Pets.Where(p=>p.Id==id&&p.CustomerId==f.CustomerId).Select(p=>p.PetCode).SingleAsync();
        var link=new WorkLink("SUPPORT",f.Receipt.AssignedSupportId);
        Assert.Equal(200,(await f.Support.Lookup(f.Staff,code,link)).Status);
        Assert.Equal(404,(await f.Support.Lookup(f.Staff,code,new("SUPPORT",Guid.NewGuid()))).Status);
        Assert.Equal(404,(await f.Support.Lookup(f.Staff,code+"%",link)).Status);
        Assert.Equal(404,(await f.Support.Lookup(f.Staff with{Reason=null},code,link)).Status);
        Assert.Equal(403,(await f.Pets.Update(f.Staff,id,new("Forbidden","CAT","UNKNOWN",5m),"bad")).Status);
    }
    [PetDevelopmentFact]
    public async Task DevelopmentSqlAdminHasIdentifiedOwnerReasonAuditAndNoOwnershipTransfer()
    {
        await using var f=new PetDevelopmentFixture(); await f.Initialize(); var pet=await f.NewPet();
        Assert.Equal(404,(await f.Pets.Detail(f.Admin,pet.Id,f.OtherId)).Status);
        Assert.Equal(403,(await f.Pets.Detail(f.Admin with{Reason=null},pet.Id,f.CustomerId)).Status);
        var result=await f.Pets.Update(f.Admin,pet.Id,new("Admin support synthetic","DOG","UNKNOWN",5.25m),pet.Version,f.CustomerId);
        Assert.Equal(200,result.Status);
        await using var db=await f.Fresh(); Assert.Equal(f.CustomerId,await db.Pets.Where(p=>p.Id==pet.Id).Select(p=>p.CustomerId).SingleAsync());
        var audit=await db.AuditLogs.Where(a=>a.CorrelationId==f.RunTag&&a.ActionCode=="PET_UPDATED").SingleAsync();
        Assert.Equal(f.Admin.UserId,audit.ActorUserId); Assert.Equal("ADMIN",audit.ActorRoleSnapshot); Assert.Equal(pet.Id.ToString(),audit.EntityId);
        Assert.Equal(f.Admin.Reason,audit.Reason); Assert.DoesNotContain("090",audit.Summary); Assert.DoesNotContain("Admin support synthetic",audit.Summary);
    }
}
