using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using SkiaSharp;

namespace PetHotel.Infrastructure.Integrations.Media;

public sealed class PetImageProcessor(IAvatarImageProcessor validation) : IPetImageProcessor, IDisposable
{
    private readonly SemaphoreSlim admission = new(2, 2);
    public async Task<ProcessedPetPhoto> Process(PetPhotoUpload file, CancellationToken ct)
    {
        if (!await admission.WaitAsync(0, ct)) throw new AvatarBusyException();
        try
        {
            using var buffer = new MemoryStream();
            var bytes = new byte[16384]; int count;
            while ((count = await file.Input.ReadAsync(bytes, ct)) > 0)
            {
                if (buffer.Length + count > AvatarRules.MaxBytes) throw new AvatarInvalidException("Mỗi ảnh tối đa 2 MB.");
                buffer.Write(bytes, 0, count);
            }
            buffer.Position = 0;
            // Same admitted JPEG/PNG, dimensions, container and orientation validation as account avatars.
            var thumbnail = await validation.Process(buffer, file.FileName, file.ContentType, ct);
            using var data = SKData.CreateCopy(buffer.ToArray()); using var codec = SKCodec.Create(data)!;
            var w = codec.Info.Width; var h = codec.Info.Height;
            using var bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) throw new AvatarInvalidException("Ảnh không đầy đủ.");
            using var decoded = SKImage.FromBitmap(bitmap);
            var swapped = (int)codec.EncodedOrigin >= 5;
            var ow = swapped ? h : w; var oh = swapped ? w : h;
            var ratio = Math.Min(1d, 1280d / Math.Max(ow, oh));
            using var surface = SKSurface.Create(new SKImageInfo(Math.Max(1, (int)(ow * ratio)), Math.Max(1, (int)(oh * ratio))));
            surface.Canvas.Clear(SKColors.White); surface.Canvas.Scale((float)ratio);
            var matrix = codec.EncodedOrigin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1,0,w,0,1,0,0,0,1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1,0,w,0,-1,h,0,0,1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1,0,0,0,-1,h,0,0,1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0,1,0,1,0,0,0,0,1),
                SKEncodedOrigin.RightTop => new SKMatrix(0,-1,h,1,0,0,0,0,1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0,-1,h,-1,0,w,0,0,1),
                SKEncodedOrigin.LeftBottom => new SKMatrix(0,1,0,-1,0,w,0,0,1),
                _ => SKMatrix.Identity
            };
            surface.Canvas.Concat(in matrix);
            surface.Canvas.DrawImage(decoded, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
            using var image = surface.Snapshot(); using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, 86);
            ct.ThrowIfCancellationRequested();
            return new(jpeg.ToArray(), thumbnail);
        }
        finally { admission.Release(); }
    }
    public void Dispose() => admission.Dispose();
}
