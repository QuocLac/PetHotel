using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Integrations.Media;
using PetHotel.Tests.Integration.Profiles;
using SkiaSharp;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetMediaImageTests
{
    [Fact]
    public async Task PetPhotoPreservesAspectRatioAndCreatesIndependentJpegThumbnail()
    {
        using var validation=new AvatarImageProcessor();using var processor=new PetImageProcessor(validation);
        using var input=new MemoryStream(AvatarImageTests.Picture(width:1600,height:1000));
        var photo=await processor.Process(new(input,"ảnh của bé.png","image/png"),default);
        using var image=SKBitmap.Decode(photo.Image);using var thumbnail=SKBitmap.Decode(photo.Thumbnail);
        Assert.Equal(1280,image.Width);Assert.Equal(800,image.Height);Assert.Equal(256,thumbnail.Width);Assert.Equal(256,thumbnail.Height);
        Assert.Equal(new byte[]{0xff,0xd8},photo.Image[..2]);Assert.NotEqual(photo.Image,photo.Thumbnail);
    }
    [Theory]
    [InlineData("svg")][InlineData("mismatch")][InlineData("oversize")][InlineData("pixels")]
    public async Task PetPhotoRejectsForgedTypeOversizeAndDecodeBombBeforePersistence(string kind)
    {
        using var validation=new AvatarImageProcessor();using var processor=new PetImageProcessor(validation);
        var bytes=kind switch {"svg"=>"<svg onload='alert(1)'/>"u8.ToArray(),"oversize"=>new byte[AvatarRules.MaxBytes+1],"pixels"=>AvatarImageTests.Picture(width:3000,height:2000),_=>AvatarImageTests.Picture()};
        using var input=new MemoryStream(bytes);
        await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(new(input,kind=="mismatch"?"a.jpg":"a.png",kind=="mismatch"?"image/jpeg":"image/png"),default));
    }
    [Theory]
    [InlineData("../secret.jpg|aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.jpg")]
    [InlineData("C:\\private.jpg")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa.jpg|../x.jpg")]
    public async Task PrivatePetStoreRejectsTraversalReferences(string reference)
    {
        var store=new LocalPetMediaStore(null,false,AppContext.BaseDirectory);
        await Assert.ThrowsAsync<IOException>(()=>store.Read(reference,false,default));
    }
}
