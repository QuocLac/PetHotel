using PetHotel.Infrastructure.Application.Profiles;
namespace PetHotel.Tests.Unit.Profiles;

public sealed class AvatarRulesTests
{
    [Theory][InlineData(0,false)][InlineData(1,true)][InlineData(2097152,true)][InlineData(2097153,false)]
    public void UploadLengthIncludesLimitAndRejectsEmptyOrOversize(long length, bool expected) => Assert.Equal(expected, AvatarRules.ValidLength(length));
    [Theory][InlineData(0,100,false)][InlineData(1,1,true)][InlineData(4096,1024,true)][InlineData(4097,1,false)][InlineData(2048,2048,true)][InlineData(2049,2048,false)][InlineData(int.MaxValue,int.MaxValue,false)]
    public void DimensionsBoundEachSideAndPixelProduct(int width,int height,bool expected) => Assert.Equal(expected,AvatarRules.ValidDimensions(width,height));
    [Fact]
    public void StorageReferenceAllowsOnlyGeneratedLowercaseJpegKey()
    {
        Assert.True(AvatarRules.ValidKey("0123456789abcdef0123456789abcdef.jpg"));
        foreach(var key in new string?[]{null,"","../outside.jpg","C:\\outside.jpg",new string('a',32)+".png",new string('A',32)+".jpg",new string('z',32)+".jpg",new string('a',31)+".jpg"}) Assert.False(AvatarRules.ValidKey(key));
    }
    [Theory][InlineData("x.JPG","image/jpeg",true)][InlineData("x.jpeg","IMAGE/JPEG",true)][InlineData("x.png","image/png",true)][InlineData("x.svg","image/svg+xml",false)][InlineData("x.png","image/jpeg",false)][InlineData("x.jpg.exe","image/jpeg",false)]
    public void TypeRequiresMatchingRasterExtensionAndContentType(string name,string type,bool expected) => Assert.Equal(expected,AvatarRules.ValidType(name,type));
    [Fact] public void VersionDetectsChangedStampAndNeverMatchesMissingValues()
    {
        var version=AvatarRules.Version("first"); Assert.Equal(64,version.Length);
        Assert.True(AvatarRules.Same(version,AvatarRules.Version("first")));
        Assert.False(AvatarRules.Same(version,AvatarRules.Version("second")));
        Assert.False(AvatarRules.Same(null,null));Assert.False(AvatarRules.Same("",""));
    }
}
