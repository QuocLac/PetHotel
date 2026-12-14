using System.Buffers.Binary;
using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;
using SkiaSharp;

namespace PetHotel.Infrastructure.Integrations.Media;

/// <summary>Uses the existing JPEG/PNG admission, adds static WebP only for reviews.
/// All output is JPEG, resized, oriented and stripped of source metadata.</summary>
public sealed class ReviewImageProcessor(IPetImageProcessor existing) : IDisposable
{
    private readonly SemaphoreSlim gate = new(2, 2);
    public async Task<ProcessedPetPhoto> Process(PetPhotoUpload file, CancellationToken ct)
    {
        if (!file.ContentType.Equals("image/webp", StringComparison.OrdinalIgnoreCase))
            return await existing.Process(file, ct);
        if (!Path.GetExtension(file.FileName).Equals(".webp", StringComparison.OrdinalIgnoreCase))
            throw new AvatarInvalidException("Định dạng ảnh không khớp tên tệp.");
        if (!await gate.WaitAsync(0, ct)) throw new AvatarBusyException();
        try
        {
            using var input = new MemoryStream();
            var buffer = new byte[16 * 1024]; int n;
            while ((n = await file.Input.ReadAsync(buffer, ct)) > 0)
            {
                if (input.Length + n > AvatarRules.MaxBytes) throw new AvatarInvalidException("Mỗi ảnh tối đa 2 MB.");
                input.Write(buffer, 0, n);
            }
            var bytes = input.ToArray();
            if (bytes.Length < 20 || !bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) ||
                !bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) ||
                BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4, 4)) != bytes.Length - 8)
                throw new AvatarInvalidException("Tệp WebP không hợp lệ.");
            using var data = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(data);
            if (codec is null || codec.EncodedFormat != SKEncodedImageFormat.Webp || codec.FrameCount > 1 ||
                !AvatarRules.ValidDimensions(codec.Info.Width, codec.Info.Height))
                throw new AvatarInvalidException("Chỉ hỗ trợ ảnh WebP tĩnh hợp lệ.");
            int w = codec.Info.Width, h = codec.Info.Height;
            using var bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
                throw new AvatarInvalidException("Ảnh không đầy đủ.");
            using var decoded = SKImage.FromBitmap(bitmap);
            var swapped = (int)codec.EncodedOrigin >= 5;
            using var oriented = SKSurface.Create(new SKImageInfo(swapped ? h : w, swapped ? w : h));
            oriented.Canvas.Clear(SKColors.White);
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
            oriented.Canvas.SetMatrix(matrix);
            oriented.Canvas.DrawImage(decoded, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
            using var source = oriented.Snapshot();
            byte[] Encode(int max, int quality)
            {
                var ratio = Math.Min(1d, max / (double)Math.Max(source.Width, source.Height));
                int width = Math.Max(1, (int)(source.Width * ratio)), height = Math.Max(1, (int)(source.Height * ratio));
                using var surface = SKSurface.Create(new SKImageInfo(width, height));
                surface.Canvas.Clear(SKColors.White);
                surface.Canvas.DrawImage(source, SKRect.Create(0, 0, source.Width, source.Height), SKRect.Create(width, height),
                    new SKSamplingOptions(SKFilterMode.Linear));
                using var snapshot = surface.Snapshot();
                using var jpeg = snapshot.Encode(SKEncodedImageFormat.Jpeg, quality);
                return jpeg.ToArray();
            }
            ct.ThrowIfCancellationRequested();
            return new(Encode(1280, 86), Encode(256, 88));
        }
        finally { gate.Release(); }
    }
    public void Dispose() => gate.Dispose();
}
