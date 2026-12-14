using PetHotel.Infrastructure.Application.Support;
using PetHotel.Infrastructure.Domain;

namespace PetHotel.Tests.Unit.Support;

public sealed class SupportRulesTests
{
    private static SupportSubmission Valid => new("Nguyễn Ánh", "+84900000000", "anh@example.invalid", "EMAIL", "Tôi muốn hỏi về không gian dành cho mèo.", true);
    [Theory]
    [InlineData("CUSTOMER", "OPEN", "CANCEL", false, 200)]
    [InlineData("CUSTOMER", "IN_PROGRESS", "CANCEL", true, 200)]
    [InlineData("CUSTOMER", "RESOLVED", "CANCEL", true, 409)]
    [InlineData("CUSTOMER", "CLOSED", "CANCEL", true, 409)]
    [InlineData("CUSTOMER", "OPEN", "ASSIGN", false, 403)]
    [InlineData("STAFF", "OPEN", "START", true, 200)]
    [InlineData("STAFF", "OPEN", "START", false, 422)]
    [InlineData("STAFF", "OPEN", "RESOLVE", true, 422)]
    [InlineData("STAFF", "IN_PROGRESS", "RESOLVE", true, 200)]
    [InlineData("STAFF", "IN_PROGRESS", "START", true, 422)]
    [InlineData("STAFF", "CLOSED", "RESOLVE", true, 409)]
    [InlineData("STAFF", "OPEN", "CLOSE", true, 403)]
    [InlineData("ADMIN", "OPEN", "ASSIGN", false, 200)]
    [InlineData("ADMIN", "OPEN", "ASSIGN", true, 422)]
    [InlineData("ADMIN", "IN_PROGRESS", "REASSIGN", true, 200)]
    [InlineData("ADMIN", "OPEN", "REASSIGN", false, 422)]
    [InlineData("ADMIN", "RESOLVED", "CLOSE", true, 200)]
    [InlineData("ADMIN", "CLOSED", "CLOSE", true, 409)]
    [InlineData("ADMIN", "OPEN", "RESOLVE", true, 403)]
    [InlineData("ANONYMOUS", "OPEN", "CANCEL", false, 403)]
    [InlineData("UNKNOWN", "OPEN", "ASSIGN", false, 403)]
    public void TransitionRequiresTheRightActorStateAndAssignment(string role, string state, string action, bool assigned, int expected) => Assert.Equal(expected, SupportRules.Transition(role, state, action, assigned));

    [Fact] public void UnicodeNormalizationAndChannelSpecificEmailPreserveMeaning()
    {
        var value = SupportRules.Normalize(Valid with { ContactName = "  Nguyễn Ánh  ", ContactPhone = " +84 900 000 000 ", TopicSummary = " Một câu hỏi.\r\nDòng thứ hai. ", PreferredChannel = "PHONE_CALL", ContactEmail = "ignored" });
        Assert.Equal("Nguyễn Ánh", value.ContactName); Assert.Equal("+84900000000", value.ContactPhone);
        Assert.Null(value.ContactEmail); Assert.Equal("Một câu hỏi.\nDòng thứ hai.", value.TopicSummary);
        Assert.Empty(SupportRules.Validate(value, ["PHONE_CALL"]));
    }
    [Theory][InlineData(1,150,500,true)][InlineData(0,150,500,false)][InlineData(1,151,500,false)][InlineData(1,150,501,false)]
    public void InputLimitsAreInclusiveAndBounded(int minimum, int nameLength, int topicLength, bool valid)
    { var x = Valid with { ContactName = new('Á', minimum == 0 ? 0 : nameLength), TopicSummary = new('ê', topicLength) }; Assert.Equal(valid, SupportRules.Validate(x, ["EMAIL"]).Count == 0); }
    [Theory][InlineData("12345678",true)][InlineData("+123456789012345",true)][InlineData("1234567",false)][InlineData("1234567890123456",false)][InlineData("１２３４５６７８",false)][InlineData("12x45678",false)]
    public void PhoneAcceptsOnlyTheApprovedAsciiRange(string phone,bool valid) => Assert.Equal(valid, !SupportRules.Validate(Valid with { ContactPhone = phone }, ["EMAIL"]).ContainsKey("ContactPhone"));
    [Fact] public void NoticeAndEnabledChannelAreRequiredAndControlsFailClosed()
    { Assert.Contains("PurposeAcknowledged",SupportRules.Validate(Valid with{PurposeAcknowledged=false},["EMAIL"]).Keys);Assert.Contains("PreferredChannel",SupportRules.Validate(Valid,["PHONE_CALL"]).Keys);Assert.Contains("ContactEmail",SupportRules.Validate(Valid with{ContactEmail="bad"},["EMAIL"]).Keys);Assert.Equal("",SupportRules.Clean("bad\0name"));Assert.Equal("",SupportRules.Clean("\ud800")); }
    [Fact] public void TicketNamespaceDoesNotGrantLegacyOrBookingAccess()
    {
        var row = new SupportRequest { TicketCode = "HLP-0123456789AB", SourceContext = "CONTACT_PAGE", TopicSummary = "Hỏi phòng" };
        Assert.True(SupportRules.IsG02(row));row.RelatedBookingId=Guid.NewGuid();Assert.False(SupportRules.IsG02(row));row.RelatedBookingId=null;row.TopicSummary="MYPET_BOOKING_OPERATIONS: reserved";Assert.False(SupportRules.IsG02(row));row.TopicSummary="Hỏi phòng";row.TicketCode="BKO-0123456789AB";Assert.False(SupportRules.IsG02(row));row.TicketCode="HLP-OOOOOOOOOOOO";Assert.False(SupportRules.IsG02(row));
        var codes=Enumerable.Range(0,100).Select(_=>SupportRules.NewCode()).ToArray();Assert.Equal(100,codes.Distinct().Count());Assert.All(codes,c=>{row.TicketCode=c;Assert.True(SupportRules.IsG02(row));});
    }
    [Fact] public void LiveChatNamespaceRequiresAuthenticatedOwnerAndKeepsLegacyIsolation()
    {
        var row=new SupportRequest { TicketCode="HLP-0123456789AB", SourceContext="CHATBOT_ESCALATION", PreferredChannel="LIVE_CHAT", TopicSummary="Xin hỗ trợ" };
        Assert.False(SupportRules.IsG02(row));
        row.CustomerId=Guid.NewGuid();Assert.True(SupportRules.IsG02(row));
        row.RelatedBookingId=Guid.NewGuid();Assert.False(SupportRules.IsG02(row));
        row.RelatedBookingId=null;row.PreferredChannel="EMAIL";Assert.False(SupportRules.IsG02(row));
    }
    [Theory][InlineData(0,20,false)][InlineData(1,20,true)][InlineData(1000,50,true)][InlineData(1001,20,false)][InlineData(1,21,false)]
    public void QueuePaginationIsBounded(int page,int size,bool valid)=>Assert.Equal(valid,SupportRules.ValidFilter(new(Page:page,Size:size)));
}
