using PetHotel.Infrastructure.Application.Profiles;
using SkiaSharp;

namespace PetHotel.Infrastructure.Integrations.Media;

// Shared admission bounds native decode allocations as well as uploaded bytes.
public sealed class AvatarImageProcessor : IAvatarImageProcessor, IDisposable
{
    private readonly SemaphoreSlim admission = new(2, 2);
    public async Task<byte[]> Process(Stream input, string fileName, string contentType, CancellationToken ct)
    {
        if (!AvatarRules.ValidType(fileName, contentType)) throw new AvatarInvalidException("Vui lòng chọn ảnh JPG hoặc PNG.");
        if (!await admission.WaitAsync(0, ct)) throw new AvatarBusyException();
        try
        {
            using var encoded = new MemoryStream();
            var buffer = new byte[16 * 1024];
            int count;
            while ((count = await input.ReadAsync(buffer, ct)) != 0)
            {
                if (encoded.Length + count > AvatarRules.MaxBytes) throw new AvatarInvalidException("Ảnh vượt quá 2 MB.");
                encoded.Write(buffer, 0, count);
            }
            if (!AvatarRules.ValidLength(encoded.Length)) throw new AvatarInvalidException("Tệp ảnh trống.");
            var bytes = encoded.ToArray();
            ValidateContainer(bytes, contentType);
            using var data = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(data);
            if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)
                || codec.FrameCount > 1) throw new AvatarInvalidException("Tệp không phải ảnh JPEG/PNG tĩnh hợp lệ.");
            if ((codec.EncodedFormat == SKEncodedImageFormat.Jpeg) != contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
                throw new AvatarInvalidException("Định dạng ảnh không khớp loại tệp.");
            var w = codec.Info.Width; var h = codec.Info.Height;
            if (!AvatarRules.ValidDimensions(w, h)) throw new AvatarInvalidException("Ảnh có kích thước quá lớn. Hãy chọn ảnh nhỏ hơn.");
            ct.ThrowIfCancellationRequested();
            using var bitmap = new SKBitmap(new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
                throw new AvatarInvalidException("Ảnh bị hỏng hoặc chưa tải đầy đủ.");
            using var decoded = SKImage.FromBitmap(bitmap);
            var swapped = (int)codec.EncodedOrigin >= 5;
            using var oriented = SKSurface.Create(new SKImageInfo(swapped ? h : w, swapped ? w : h));
            var matrix = codec.EncodedOrigin switch
            {
                SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
                SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
                SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
                SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
                SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
                _ => SKMatrix.Identity
            };
            oriented.Canvas.SetMatrix(matrix);
            oriented.Canvas.DrawImage(decoded, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
            using var source = oriented.Snapshot();
            var side = Math.Min(source.Width, source.Height);
            var crop = SKRect.Create((source.Width - side) / 2f, (source.Height - side) / 2f, side, side);
            using var output = SKSurface.Create(new SKImageInfo(AvatarRules.OutputSize, AvatarRules.OutputSize));
            output.Canvas.Clear(SKColors.White);
            output.Canvas.DrawImage(source, crop, SKRect.Create(AvatarRules.OutputSize, AvatarRules.OutputSize), new SKSamplingOptions(SKFilterMode.Linear));
            using var final = output.Snapshot();
            using var jpeg = final.Encode(SKEncodedImageFormat.Jpeg, 88);
            ct.ThrowIfCancellationRequested();
            return jpeg.ToArray();
        }
        finally { admission.Release(); }
    }
    private static void ValidateContainer(byte[] bytes, string type)
    {
        if (type.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase))
        {
            if (bytes.Length < 4 || bytes[^2] != 0xff || bytes[^1] != 0xd9)
                throw new AvatarInvalidException("Ảnh JPEG bị hỏng hoặc chưa tải đầy đủ.");
            return;
        }
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (bytes.Length < 20 || !bytes.AsSpan(0, 8).SequenceEqual(signature)) throw new AvatarInvalidException("Tệp không phải ảnh PNG hợp lệ.");
        for (var position = 8; position <= bytes.Length - 12;)
        {
            var size = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(position, 4));
            if (size > bytes.Length - position - 12) break;
            var chunk = bytes.AsSpan(position + 4, 4);
            if (chunk.SequenceEqual("acTL"u8)) throw new AvatarInvalidException("Chỉ hỗ trợ ảnh tĩnh.");
            position += (int)size + 12;
            if (chunk.SequenceEqual("IEND"u8) && size == 0 && position == bytes.Length) return;
        }
        throw new AvatarInvalidException("Ảnh PNG bị hỏng hoặc chưa tải đầy đủ.");
    }
    public void Dispose() => admission.Dispose();
}
