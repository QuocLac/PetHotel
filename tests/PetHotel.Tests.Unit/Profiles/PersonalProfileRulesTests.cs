using PetHotel.Infrastructure.Application.Profiles;

namespace PetHotel.Tests.Unit.Profiles;

public sealed class PersonalProfileRulesTests
{
    [Theory]
    [InlineData("null")][InlineData("empty")][InlineData("spaces")][InlineData("control")][InlineData("line")][InlineData("paragraph")][InlineData("too-long")][InlineData("unpaired-surrogate")]
    public void InvalidNamePartitionsAreRejected(string caseId)
    {
        var value = caseId switch { "null" => null, "empty" => "", "spaces" => "   ", "control" => "Tên\tthật", "line" => "Tên\u2028thật", "paragraph" => "Tên\u2029thật", "too-long" => new string('a',151), _ => "a\uD800" };
        Assert.Null(PersonalProfileRules.Name(value));
    }
    [Fact] public void VietnameseNameIsNfcTrimmedAndAcceptsBothBoundaries()
    {
        Assert.Equal("Nguyễn Ánh", PersonalProfileRules.Name("  Nguye\u0302\u0303n A\u0301nh  "));
        Assert.Equal("A", PersonalProfileRules.Name(" A "));
        Assert.Equal(new string('a',150), PersonalProfileRules.Name(new string('a',150)));
    }
    [Theory][InlineData("empty")][InlineData("spaces")][InlineData("null")]
    public void OptionalPhoneClearsToNull(string caseId)
    { Assert.True(PersonalProfileRules.Phone(caseId == "null" ? null : caseId == "empty" ? "" : "   ",out var actual)); Assert.Null(actual); }
    [Theory][InlineData("short")][InlineData("long")][InlineData("unicode-digits")][InlineData("letters")][InlineData("middle-plus")][InlineData("two-plus")][InlineData("extension")][InlineData("control")]
    public void InvalidContactPhonePartitionsAreRejected(string caseId)
    {
        var value = caseId switch { "short"=>"1234567", "long"=>"1234567890123456", "unicode-digits"=>"１２３４５６７８", "letters"=>"abcdefgh", "middle-plus"=>"1234+5678", "two-plus"=>"++12345678", "extension"=>"12345678x1", _=>"1234\n5678" };
        Assert.False(PersonalProfileRules.Phone(value,out var actual)); Assert.Null(actual);
    }
    [Theory][InlineData("12345678","12345678")][InlineData("+123456789012345","+123456789012345")][InlineData("+84 (90) 123-45.67","+84901234567")]
    public void ContactPhoneNormalizesOnlyApprovedSeparators(string input,string expected)
    { Assert.True(PersonalProfileRules.Phone(input,out var actual)); Assert.Equal(expected,actual); }
    [Fact] public void PersonalVersionIncludesEmploymentMetadataAndRejectsRoleExpansion()
    {
        var id=Guid.NewGuid(); var date=new DateTime(2026,11,6,0,0,0,DateTimeKind.Utc);
        var version=PersonalProfileRules.Version("stamp",id,date,"STAFF-1");
        Assert.Equal(64,version.Length); Assert.NotEqual(version,PersonalProfileRules.Version("new",id,date,"STAFF-1"));
        Assert.NotEqual(version,PersonalProfileRules.Version("stamp",null,null,null));
        Assert.NotEqual(version,PersonalProfileRules.Version("stamp",id,date.AddMilliseconds(1),"STAFF-1"));
        Assert.NotEqual(version,PersonalProfileRules.Version("stamp",id,date,"STAFF-2"));
        Assert.True(PersonalProfileRules.Internal("STAFF"));Assert.True(PersonalProfileRules.Internal("ADMIN"));Assert.False(PersonalProfileRules.Internal("CUSTOMER"));Assert.False(PersonalProfileRules.Internal("staff"));
    }
}
