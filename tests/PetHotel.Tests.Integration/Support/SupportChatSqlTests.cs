using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure.Application.Auth;
using PetHotel.Infrastructure.Application.Pets;
using SkiaSharp;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Domain;
using PetHotel.Infrastructure.Persistence;
using PetHotel.Infrastructure.Persistence.Support;
using PetHotel.Tests.Integration.Bookings;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Support;

[Collection("IsolatedSqlServer")]
public sealed class SupportChatSqlTests(SqlFixture isolated, BookingLocalDbFixture local) : IClassFixture<BookingLocalDbFixture>
{
    private sealed class VerifiedFixtureTarget(string database,string server) : ISupportChatDatabaseGuard
    {
        public Task Verify(AppDbContext db,CancellationToken ct)
        {
            var c=db.Database.GetDbConnection();
            if(c.Database!=database || !string.Equals(c.DataSource,server,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Not the verified fixture database.");
            return Task.CompletedTask;
        }
    }

    [SqlServerFact(localBooking:true)]
    [Trait("Category","SqlServer")]
    public async Task ConversationEnforcesOwnerAssignmentIdempotencyReadAndClosure()
    {
        var fixture=local.Sql??isolated;
        var graph=await fixture.SeedIsolatedGraphAsync();
        var admin=SqlFixture.NewActiveUser("chat-admin");
        var staff2=SqlFixture.NewActiveUser("chat-staff2");
        var ticket=Guid.NewGuid(); var foreign=Guid.NewGuid(); var guest=Guid.NewGuid();
        var now=DateTime.UtcNow;
        string database,server;
        await using(var db=await fixture.CreateAppDbContextAsync())
        {
            var connection=db.Database.GetDbConnection(); database=connection.Database; server=connection.DataSource;
            db.Users.AddRange(admin,staff2); await db.SaveChangesAsync();
            var roles=await db.Roles.ToDictionaryAsync(x=>x.NormalizedName!,x=>x.Id);
            foreach(var pair in new[]{(graph.CustomerAUser.Id,"CUSTOMER"),(graph.CustomerBUser.Id,"CUSTOMER"),(graph.StaffUser.Id,"STAFF"),(staff2.Id,"STAFF"),(admin.Id,"ADMIN")})
                db.UserRoles.Add(new IdentityUserRole<Guid>{UserId=pair.Item1,RoleId=roles[pair.Item2]});
            foreach(var staff in new[]{graph.StaffUser.Id,staff2.Id})
                db.StaffProfiles.Add(new(){UserId=staff,StaffCode="QA-"+Guid.NewGuid().ToString("N")[..16],CreatedByUserId=admin.Id,IsActiveDuty=true,CreatedAtUtc=now,UpdatedAtUtc=now});
            SupportRequest Ticket(Guid id,Guid? owner)=>new(){Id=id,CustomerId=owner,TicketCode=SupportRules.NewCode(),ContactName="QA",ContactPhone="0901234567",PreferredChannel="PHONE_CALL",SourceContext="CONTACT_PAGE",TopicSummary="Chat QA",CreatedAtUtc=now};
            var live=Ticket(ticket,graph.CustomerA.Id);
            live.ContactPhone="";live.PreferredChannel="LIVE_CHAT";live.SourceContext="CHATBOT_ESCALATION";
            db.SupportRequests.AddRange(live,Ticket(foreign,graph.CustomerB.Id),Ticket(guest,null));
            await db.SaveChangesAsync();
        }
        await using var provider=await fixture.BuildRuntimeServiceProviderAsync(configure:s=>{
            s.AddSingleton(new AuthFingerprint(new byte[32],"QA"));
            s.AddSingleton<ISupportChatDatabaseGuard>(new VerifiedFixtureTarget(database,server));
        });
        var owner=new SupportActor(graph.CustomerAUser.Id,"CUSTOMER",graph.CustomerAUser.SecurityStamp!,"qa");
        var other=new SupportActor(graph.CustomerBUser.Id,"CUSTOMER",graph.CustomerBUser.SecurityStamp!,"qa");
        var staffActor=new SupportActor(graph.StaffUser.Id,"STAFF",graph.StaffUser.SecurityStamp!,"qa");
        var staffActor2=new SupportActor(staff2.Id,"STAFF",staff2.SecurityStamp!,"qa");
        var adminActor=new SupportActor(admin.Id,"ADMIN",admin.SecurityStamp!,"qa");
        async Task<SupportResult<SupportChatPage>> Read(SupportActor actor,Guid id,long? after=null)
        {await using var s=provider.CreateAsyncScope();return await s.ServiceProvider.GetRequiredService<SqlSupportChat>().Read(actor,id,after,null,default);}
        async Task<SupportResult<long>> Send(SupportActor actor,Guid id,Guid client,string body,byte[]? bytes=null)
        {using var input=bytes is null?null:new MemoryStream(bytes);await using var s=provider.CreateAsyncScope();return await s.ServiceProvider.GetRequiredService<SqlSupportChat>().Send(actor,id,client,body,false,default,input is null?null:new PetPhotoUpload(input,"qa.png","image/png"));}
        async Task<byte[]?> Photo(SupportActor actor,Guid id,long message)
        {await using var s=provider.CreateAsyncScope();return await s.ServiceProvider.GetRequiredService<SqlSupportChat>().Photo(actor,id,message,true,default);}
        async Task<SupportResult<long>> Mark(SupportActor actor,long message)
        {await using var s=provider.CreateAsyncScope();return await s.ServiceProvider.GetRequiredService<SqlSupportChat>().MarkRead(actor,ticket,message,default);}
        async Task State(string state,Guid? assigned)
        {
            await using var db=await fixture.CreateAppDbContextAsync();
            var row=await db.SupportRequests.SingleAsync(x=>x.Id==ticket);
            row.Status=state;row.AssignedStaffUserId=assigned;
            if(state=="CLOSED"){row.ResolvedAtUtc=DateTime.UtcNow;row.StaffResolutionNote="QA: đã kết thúc";}
            await db.SaveChangesAsync();
        }
        Assert.Equal(404,(await Read(other,ticket)).Status);
        Assert.Equal(404,(await Read(staffActor,ticket)).Status);
        Assert.Equal(404,(await Read(adminActor,guest)).Status);
        Assert.Equal(404,(await Read(owner with {Stamp="invalid"},ticket)).Status);
        Assert.Equal(422,(await Send(owner,ticket,Guid.NewGuid()," ")).Status);
        var client=Guid.NewGuid();
        var result=await Task.WhenAll(Send(owner,ticket,client,"Xin hỗ trợ"),Send(owner,ticket,client,"Xin hỗ trợ"));
        var created=Assert.Single(result,x=>x.Status==201);
        Assert.Equal(created.Value,Assert.Single(result,x=>x.Status==200).Value);
        Assert.Equal(409,(await Send(owner,ticket,client,"Khác nội dung")).Status);
        Assert.Equal(403,(await Send(adminActor,ticket,Guid.NewGuid(),"Không gửi")).Status);
        await State("IN_PROGRESS",graph.StaffUser.Id);
        Assert.True((await Read(staffActor,ticket)).Value!.CanSend);
        Assert.Equal(404,(await Read(staffActor2,ticket)).Status);
        Assert.Equal(422,(await Send(staffActor,ticket,Guid.NewGuid(),"Ảnh sai",[1,2,3])).Status);
        using var surface=SKSurface.Create(new SKImageInfo(64,64));
        surface.Canvas.Clear(SKColors.Coral);
        using var image=surface.Snapshot();
        using var encoded=image.Encode(SKEncodedImageFormat.Png,100);
        var png=encoded.ToArray();var replyClient=Guid.NewGuid();
        var reply=await Send(staffActor,ticket,replyClient,"MyPet đã tiếp nhận",png);
        Assert.Equal(201,reply.Status);
        Assert.True(Assert.Single((await Read(owner,ticket,created.Value)).Value!.Messages).HasImage);
        Assert.Equal(200,(await Send(staffActor,ticket,replyClient,"MyPet đã tiếp nhận",png)).Status);
        Assert.Equal(409,(await Send(staffActor,ticket,replyClient,"MyPet đã tiếp nhận")).Status);
        Assert.NotNull(await Photo(owner,ticket,reply.Value));
        Assert.NotNull(await Photo(adminActor,ticket,reply.Value));
        Assert.Null(await Photo(other,ticket,reply.Value));
        Assert.Null(await Photo(owner,foreign,reply.Value));
        Assert.Equal(200,(await Mark(owner,reply.Value)).Status);
        Assert.Equal(reply.Value,(await Mark(owner,created.Value)).Value);
        var foreignMessage=await Send(other,foreign,Guid.NewGuid(),"Riêng tư");
        Assert.Equal(422,(await Mark(owner,foreignMessage.Value)).Status);
        await State("IN_PROGRESS",staff2.Id);
        Assert.Equal(404,(await Read(staffActor,ticket)).Status);
        Assert.Null(await Photo(staffActor,ticket,reply.Value));
        Assert.NotNull(await Photo(staffActor2,ticket,reply.Value));
        Assert.Equal(404,(await Send(staffActor,ticket,Guid.NewGuid(),"Không được gửi")).Status);
        Assert.True((await Read(staffActor2,ticket)).Value!.CanSend);
        await State("CLOSED",staff2.Id);
        Assert.False((await Read(owner,ticket)).Value!.CanSend);
        Assert.Equal(409,(await Send(owner,ticket,Guid.NewGuid(),"Đã đóng")).Status);
        await using var check=await fixture.CreateAppDbContextAsync();
        Assert.Equal(2,await check.SupportMessages.CountAsync(x=>x.SupportRequestId==ticket));
        Assert.Equal(1,await check.InAppNotifications.CountAsync(x=>x.TargetEntityId==ticket.ToString("D")&&x.NotificationType=="SUPPORT_REPLY"));
    }
}
