using PetHotel.Infrastructure.Application.Admin;
namespace PetHotel.Tests.Unit.Admin;
public sealed class AdminRulesTests
{
    private static StaffCreation Valid()=>new("Nhân viên kiểm thử","adm001@example.invalid",null,"STAFF","ADM001-UNIT",null,null,"Upperlower73");
    [Fact] public void CreateAcceptsBusinessPasswordWithoutSpecialCharacter()=>Assert.Null(AdminRules.Validate(Valid()));
    [Theory][InlineData(0,false)][InlineData(9,false)][InlineData(10,true)][InlineData(500,true)][InlineData(501,false)]
    public void ReasonUsesTrimmedTenToFiveHundredBoundary(int length,bool expected)=>Assert.Equal(expected,AdminRules.Reason("  "+new string('x',length)+"  "));
    [Theory][InlineData("CUSTOMER",false)][InlineData("STAFF",true)][InlineData("ADMIN",true)][InlineData("admin",false)][InlineData("",false)]
    public void OnlyExactInternalRoleCanBeAssigned(string role,bool expected)=>Assert.Equal(expected,AdminRules.Internal(role));
    [Theory][InlineData("Lock")][InlineData("Deactivate")][InlineData("ChangeRole")]
    public void LastActiveAdminIsGuardedIndependentlyOfSelf(string action)
    {Assert.False(AdminRules.LastAdmin("ADMIN","ACTIVE",1,action,"STAFF"));Assert.True(AdminRules.LastAdmin("ADMIN","ACTIVE",2,action,"STAFF"));Assert.True(AdminRules.LastAdmin("STAFF","ACTIVE",1,action,"ADMIN"));}
    [Theory][InlineData(0,25,false)][InlineData(1,0,false)][InlineData(1,1,true)][InlineData(1,100,true)][InlineData(1,101,false)][InlineData(1000001,25,false)]
    public void PagingRejectsInvalidBounds(int page,int size,bool expected)=>Assert.Equal(expected,AdminRules.ValidSearch(new(Page:page,PageSize:size)));
    [Fact] public void SearchRejectsInvalidRoleStatusAndOversizedKeyword()
    {Assert.False(AdminRules.ValidSearch(new(Role:"ROOT")));Assert.False(AdminRules.ValidSearch(new(Status:"DISABLED")));Assert.False(AdminRules.ValidSearch(new(Q:new string('x',255))));Assert.True(AdminRules.ValidSearch(new(Q:"%_",Role:"ADMIN",Status:"LOCKED")));}
    [Fact] public void CreationValidatesEveryFieldWithoutChangingApprovedFormats()
    {
        var input=Valid();Assert.Null(AdminRules.Validate(input with{StaffCode=" nhân viên 01 ",FullName=new string('a',150),JobTitle=new string('b',100),PhoneNumber=new string('1',20)}));
        Assert.NotNull(AdminRules.Validate(input with{FullName=" "}));Assert.NotNull(AdminRules.Validate(input with{FullName=new string('x',151)}));
        Assert.NotNull(AdminRules.Validate(input with{Email="not-an-email"}));Assert.NotNull(AdminRules.Validate(input with{Role="CUSTOMER"}));
        Assert.Null(AdminRules.Validate(input with { StaffCode = null }));
        Assert.NotNull(AdminRules.Validate(input with{JobTitle=new string('x',101)}));Assert.NotNull(AdminRules.Validate(input with{PhoneNumber=new string('1',21)}));
    }
    [Theory][InlineData(7,false)][InlineData(8,true)][InlineData(128,true)][InlineData(129,false)]
    public void CreationPasswordLengthUsesBusinessBounds(int length,bool expected)
    {var password="aA1"+new string('x',length-3);Assert.Equal(expected,AdminRules.Validate(Valid() with{InitialPassword=password}) is null);}
    [Fact] public void DateOnlyAuditRangeUsesVietnamDayAndPreservesExactUtcTimestamp()
    {
        Assert.Equal(new DateTime(2026,11,2,17,0,0,DateTimeKind.Utc),AdminAuditTime.Bound("2026-11-03",null,false));
        Assert.Equal(new DateTime(2026,11,3,16,59,59,999,DateTimeKind.Utc),AdminAuditTime.Bound("2026-11-03",null,true));
        var exact=new DateTime(2026,11,3,9,20,30,DateTimeKind.Utc);Assert.Equal(exact,AdminAuditTime.Bound("2026-11-03T09:20:30Z",exact,true));
    }
    [Fact] public void CreationPasswordRequiresAllThreeAsciiClasses()
    {foreach(var value in new[]{"lowercase99","UPPERCASE99","Upperlower","abcdefghĤ1"})Assert.NotNull(AdminRules.Validate(Valid() with{InitialPassword=value}));}
}
