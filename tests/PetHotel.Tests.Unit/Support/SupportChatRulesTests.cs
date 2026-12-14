using PetHotel.Infrastructure.Application.Support;

namespace PetHotel.Tests.Unit.Support;

public sealed class SupportChatRulesTests
{
    [Theory]
    [InlineData("CUSTOMER","OPEN",false,true)]
    [InlineData("CUSTOMER","IN_PROGRESS",true,true)]
    [InlineData("CUSTOMER","RESOLVED",true,false)]
    [InlineData("CUSTOMER","CLOSED",false,false)]
    [InlineData("STAFF","OPEN",true,false)]
    [InlineData("STAFF","IN_PROGRESS",false,false)]
    [InlineData("STAFF","IN_PROGRESS",true,true)]
    [InlineData("STAFF","CLOSED",true,false)]
    [InlineData("ADMIN","IN_PROGRESS",true,false)]
    [InlineData("ANONYMOUS","OPEN",false,false)]
    public void SendGate(string role,string status,bool assigned,bool expected) =>
        Assert.Equal(expected,SupportChatRules.CanSend(role,status,assigned));

    [Fact]
    public void ValidBodyAndMonotonicReadCursor()
    {
        Assert.False(SupportChatRules.ValidBody(null));
        Assert.False(SupportChatRules.ValidBody("   "));
        Assert.True(SupportChatRules.ValidBody(new string('a',2000)));
        Assert.False(SupportChatRules.ValidBody(new string('a',2001)));
        Assert.Equal(10L,SupportChatRules.Advance(10,3));
        Assert.Equal(12L,SupportChatRules.Advance(10,12));
    }
}
