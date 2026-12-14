using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Infrastructure.Domain;
namespace PetHotel.Tests.Unit.PublicInformation;

public sealed class PublicInformationRulesTests
{
    [Theory]
    [InlineData("PHONE_CALL","+84900000000",true,"tel:+84900000000")]
    [InlineData("PHONE_CALL","123",true,null)]
    [InlineData("PHONE_CALL","+84900000000",false,null)]
    [InlineData("EMAIL","support@example.invalid",true,"mailto:support@example.invalid")]
    [InlineData("EMAIL","x@example.invalid?bcc=victim@example.invalid",true,null)]
    [InlineData("DIRECTIONS","https://www.google.com/maps/dir/?api=1&destination=MyPet%20H%E1%BB%93%20Ch%C3%AD%20Minh",true,"https://www.google.com/maps/dir/?api=1&destination=MyPet%20H%E1%BB%93%20Ch%C3%AD%20Minh")]
    [InlineData("DIRECTIONS","https://www.google.com.evil.invalid/maps/dir/?api=1&destination=x",true,null)]
    [InlineData("DIRECTIONS","https://www.google.com/maps/dir/?api=1&destination=x&destination=y",true,null)]
    [InlineData("DIRECTIONS","https://www.google.com/maps/dir/?api=1&destination=%0aevil",true,null)]
    [InlineData("DIRECTIONS","https://user:pass@www.google.com/maps/dir/?api=1&destination=x",true,null)]
    [InlineData("DIRECTIONS","https://www.google.com:444/maps/dir/?api=1&destination=x",true,null)]
    [InlineData("DIRECTIONS","javascript:alert(1)",true,null)]
    [InlineData("DIRECTIONS","https://www.google.com/maps/dir/?api=1&destination=x",false,null)]
    [InlineData("ZALO","https://zalo.me/0900000000",true,"https://zalo.me/0900000000")]
    [InlineData("ZALO","https://zalo.me/",true,null)]
    public void ExternalHandoffRequiresVerifiedExactDestination(string kind,string value,bool approved,string? expected)=>Assert.Equal(expected,PublicInformationRules.Href(kind,value,approved));
    [Fact] public void EntireProfileMustMatchAndAssumedProfileIsDevelopmentOnly()
    {
        var row=new HotelProfileSetting{HotelName="MyPet",AddressText="Thành phố Hồ Chí Minh",OpeningHoursText="08:00–20:00",StandardCheckInTime=new(14,0),StandardCheckOutTime=new(12,0),HotlinePhone="",SupportEmail="support@mypet.invalid"};
        var p=new ApprovedHotelProfile(row.HotelName,row.AddressText,row.OpeningHoursText,row.StandardCheckInTime,row.StandardCheckOutTime,row.HotlinePhone,row.SupportEmail,null,null,null,null);
        var approval=new PublicContentApproval{ApprovalRecord="Human GO",Profile=p,AssumedDevelopmentProfile=true};
        var publicCard=PublicInformationRules.Present(row,approval,true);Assert.NotNull(publicCard);Assert.Null(publicCard.EmailHref);Assert.Null(publicCard.DirectionsHref);Assert.Null(PublicInformationRules.Present(row,approval,false));
        row.AddressText+=" changed";Assert.Null(PublicInformationRules.Present(row,approval,true));
    }
    [Theory][InlineData("PRIVACY_POLICY","v1.0",true)][InlineData("G02_SUPPORT_PURPOSE","v1.0",true)][InlineData("../../secret","v1.0",false)][InlineData("G02_SUPPORT_PURPOSE","../draft",false)]
    public void PolicyRoutesCannotSelectArbitraryStorage(string code,string version,bool valid)=>Assert.Equal(valid,PublicInformationRules.ValidPolicyCode(code)&&PublicInformationRules.ValidVersion(version));
}
