using System.Text;
using PetHotel.Infrastructure.Application.Profiles;
using PetHotel.Infrastructure.Integrations.Media;
using SkiaSharp;
namespace PetHotel.Tests.Integration.Profiles;

public sealed class AvatarImageTests
{
    internal static byte[] Picture(SKEncodedImageFormat format=SKEncodedImageFormat.Png, int width=80,int height=40)
    {
        using var surface=SKSurface.Create(new SKImageInfo(width,height));surface.Canvas.Clear(format==SKEncodedImageFormat.Jpeg?SKColors.White:SKColors.Transparent);
        using var paint=new SKPaint{Color=SKColors.CornflowerBlue};surface.Canvas.DrawRect(0,0,width/2f,height,paint);
        using var image=surface.Snapshot();using var encoded=image.Encode(format,90);return encoded.ToArray();
    }
    [Theory][InlineData("png")][InlineData("jpeg")]
    public async Task ActualRasterIsCroppedAndReencodedAsOpaque256Jpeg(string kind)
    {
        using var processor=new AvatarImageProcessor();using var stream=new MemoryStream(Picture(kind=="png"?SKEncodedImageFormat.Png:SKEncodedImageFormat.Jpeg));
        var result=await processor.Process(stream,"fixture."+kind,"image/"+kind,default);
        using var data=SKData.CreateCopy(result);using var codec=SKCodec.Create(data);
        Assert.Equal(SKEncodedImageFormat.Jpeg,codec.EncodedFormat);Assert.Equal(256,codec.Info.Width);Assert.Equal(256,codec.Info.Height);
        using var decoded=SKBitmap.Decode(result);Assert.True(decoded.GetPixel(250,128).Red>240);Assert.True(decoded.GetPixel(5,128).Blue>150);
    }
    [Fact] public async Task CorruptTruncatedMismatchedAndSvgFilesAreRejected()
    {
        using var processor=new AvatarImageProcessor();
        foreach(var bytes in new[]{Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'/ >"),Picture()[..24],Array.Empty<byte>()})
        {using var stream=new MemoryStream(bytes);await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(stream,"a.png","image/png",default));}
        using var mismatched=new MemoryStream(Picture());await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(mismatched,"a.jpg","image/jpeg",default));
        using var truncated=new MemoryStream(Picture()[..^10]);await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(truncated,"a.png","image/png",default));
    }
    [Fact] public async Task StreamLimitIsEnforcedIndependentlyOfDeclaredUploadLength()
    {
        using var processor=new AvatarImageProcessor();using var stream=new MemoryStream(new byte[AvatarRules.MaxBytes+1]);
        await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(stream,"large.png","image/png",default));
    }
    [Fact] public async Task HeaderDimensionsAreRejectedBeforePixelDecode()
    {
        var bytes=Picture();System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16,4),4097);
        // Repair PNG IHDR CRC so the header is valid; the encoded pixels deliberately do not match.
        uint crc=0xffffffff;foreach(var b in bytes.AsSpan(12,17)){crc^=b;for(var bit=0;bit<8;bit++)crc=(crc>>1)^((crc&1)!=0?0xedb88320u:0);}
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(29,4),~crc);
        using var processor=new AvatarImageProcessor();using var stream=new MemoryStream(bytes);
        var error=await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(stream,"huge.png","image/png",default));Assert.Contains("kích thước",error.Message);
    }
    [Theory][InlineData(1,"RGBY")][InlineData(2,"GRYB")][InlineData(3,"YBGR")][InlineData(4,"BYRG")]
    [InlineData(5,"RBGY")][InlineData(6,"BRYG")][InlineData(7,"YGBR")][InlineData(8,"GYRB")]
    public async Task ExifOrientationIsAppliedAndOriginalMetadataIsRemoved(int orientation,string corners)
    {
        using var surface=SKSurface.Create(new SKImageInfo(64,64));using var paint=new SKPaint();
        SKColor[] colors=[SKColors.Red,SKColors.Lime,SKColors.Blue,SKColors.Yellow];
        for(var i=0;i<4;i++){paint.Color=colors[i];surface.Canvas.DrawRect(i%2*32,i/2*32,32,32,paint);}
        using var original=surface.Snapshot();using var encoded=original.Encode(SKEncodedImageFormat.Jpeg,95);var jpeg=encoded.ToArray();
        // Independent corner oracle covers rotations and mirrored/transposed EXIF orientations.
        byte[] exif=[0xff,0xe1,0,34,69,120,105,102,0,0,73,73,42,0,8,0,0,0,1,0,0x12,1,3,0,1,0,0,0,3,0,0,0,0,0,0,0];
        exif[28]=(byte)orientation;
        var bytes=jpeg[..2].Concat(exif).Concat(jpeg[2..]).ToArray();
        using var processor=new AvatarImageProcessor();using var stream=new MemoryStream(bytes);
        var result=await processor.Process(stream,"portrait.jpg","image/jpeg",default);
        using var decoded=SKBitmap.Decode(result);
        for(var i=0;i<4;i++)
        {
            var expected=corners[i] switch{'R'=>SKColors.Red,'G'=>SKColors.Lime,'B'=>SKColors.Blue,_=>SKColors.Yellow};var actual=decoded.GetPixel(i%2*128+64,i/2*128+64);
            Assert.InRange(Math.Abs(expected.Red-actual.Red)+Math.Abs(expected.Green-actual.Green)+Math.Abs(expected.Blue-actual.Blue),0,60);
        }
        Assert.False(Encoding.Latin1.GetString(result).Contains("Exif",StringComparison.Ordinal));
    }
    [Fact] public async Task PrivateStoreRoundTripsGeneratedReferencesAndDeletesOnlyItsFile()
    {
        var root=Path.Combine(Path.GetTempPath(),"PetHotel-avatar-test-"+Guid.NewGuid().ToString("N"));
        var store=new LocalAvatarStore(new(root,true));
        try
        {
            var bytes=Picture(SKEncodedImageFormat.Jpeg);var key=await store.Write(bytes,default);
            Assert.True(AvatarRules.ValidKey(key));Assert.Equal(bytes,await store.Read(key,default));
            foreach(var malicious in new[]{"../outside.jpg",Path.Combine(root,"outside.jpg"),"not-a-guid.jpg"})
                await Assert.ThrowsAsync<IOException>(()=>store.Delete(malicious,default));
            Assert.Single(Directory.GetFiles(root));await store.Delete(key,default);Assert.Null(await store.Read(key,default));Assert.Empty(Directory.GetFiles(root));
        }
        finally {if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Fact] public async Task MissingExternalStorageAndCanceledWriteFailWithoutPartialFile()
    {
        var unconfigured=new LocalAvatarStore(new(null));await Assert.ThrowsAsync<IOException>(()=>unconfigured.Write([1],default));
        var root=Path.Combine(Path.GetTempPath(),"PetHotel-avatar-test-"+Guid.NewGuid().ToString("N"));var store=new LocalAvatarStore(new(root,true));
        try{using var canceled=new CancellationTokenSource();canceled.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>store.Write(Picture(),canceled.Token));Assert.Empty(Directory.GetFiles(root));}
        finally{if(Directory.Exists(root))Directory.Delete(root,true);}
    }
    [Fact] public async Task AnimatedPngAndTrailingPayloadAreRejected()
    {
        var png=Picture();byte[] animationChunk=[0,0,0,8,97,99,84,76,0,0,0,2,0,0,0,0,0,0,0,0];
        using var processor=new AvatarImageProcessor();
        foreach(var bytes in new[]{png[..33].Concat(animationChunk).Concat(png[33..]).ToArray(),png.Concat(new byte[]{1}).ToArray()})
        {using var stream=new MemoryStream(bytes);await Assert.ThrowsAsync<AvatarInvalidException>(()=>processor.Process(stream,"a.png","image/png",default));}
    }
    [Fact] public async Task ParallelDecodeIsBoundedAndCancellationReleasesAdmission()
    {
        using var processor=new AvatarImageProcessor();using var first=new WaitingStream(Picture());using var second=new WaitingStream(Picture());
        var a=processor.Process(first,"a.png","image/png",default);var b=processor.Process(second,"b.png","image/png",default);
        await Task.WhenAll(first.Entered.Task,second.Entered.Task).WaitAsync(TimeSpan.FromSeconds(5));
        using var third=new MemoryStream(Picture());await Assert.ThrowsAsync<AvatarBusyException>(()=>processor.Process(third,"c.png","image/png",default));
        first.Release.TrySetResult();second.Release.TrySetResult();Assert.Equal(2,(await Task.WhenAll(a,b)).Length);
        using var canceled=new CancellationTokenSource();canceled.Cancel();using var fourth=new MemoryStream(Picture());await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>processor.Process(fourth,"d.png","image/png",canceled.Token));
        using var final=new MemoryStream(Picture());Assert.NotEmpty(await processor.Process(final,"e.png","image/png",default));
    }
    private sealed class WaitingStream(byte[] bytes):MemoryStream(bytes)
    {
        internal readonly TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken ct=default)
        {Entered.TrySetResult();await Release.Task.WaitAsync(ct);return await base.ReadAsync(buffer,ct);}
    }
}
