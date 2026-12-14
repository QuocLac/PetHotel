using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;
using PetHotel.Infrastructure.Application.Support;
using PetHotel.Web.Security.Auth;
using PetHotel.Web.Security.Support;

namespace PetHotel.Tests.Integration.Support;

public sealed class AssistantHandoffTests
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void TransferIsProtectedOwnerBoundStampBoundAndExpires()
    {
        var clock=new Clock(new DateTimeOffset(2026,11,26,0,0,0,TimeSpan.Zero));
        var handoff=new AssistantHandoff(new EphemeralDataProtectionProvider(),clock);
        var id=Guid.NewGuid();
        var claims=new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier,id.ToString()),
            new Claim(ClaimTypes.Role,"CUSTOMER"),
            new Claim(SessionSecurity.Stamp,"qa-stamp")
        },"qa"));
        var actor=new SupportActor(id,"CUSTOMER","qa-stamp","qa");
        var token=handoff.Issue(claims,"Câu hỏi QA","Câu trả lời QA");
        Assert.NotNull(token);
        Assert.Contains("Câu trả lời QA",handoff.Read(actor,token)!.Body);
        Assert.Null(handoff.Read(actor with{UserId=Guid.NewGuid()},token));
        Assert.Null(handoff.Read(actor with{Stamp="changed"},token));
        Assert.Null(handoff.Read(actor with{Role="STAFF"},token));
        Assert.Null(handoff.Read(actor,"invalid-token"));
        clock.Now=clock.Now.AddHours(2);
        Assert.Null(handoff.Read(actor,token));
    }
}
