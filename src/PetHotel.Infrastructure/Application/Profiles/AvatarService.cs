using System.Security.Cryptography;
using System.Text;

namespace PetHotel.Infrastructure.Application.Profiles;

public sealed record AvatarActor(Guid Id, string Stamp, string Role, string Ip = "", string Correlation = "");
public sealed record AvatarProfile(string Name, bool HasAvatar, string Version);
public sealed record AvatarResult(int Status, string Message);
public interface IAvatarService
{
    Task<AvatarProfile?> Profile(AvatarActor actor, CancellationToken ct = default);
    Task<byte[]?> Image(AvatarActor actor, Guid target, CancellationToken ct = default);
    Task<AvatarResult> Replace(AvatarActor actor, string version, Stream input, string fileName, string contentType, CancellationToken ct = default);
    Task<AvatarResult> Remove(AvatarActor actor, string version, CancellationToken ct = default);
}
public interface IAvatarStore
{
    Task<string> Write(byte[] image, CancellationToken ct);
    Task<byte[]?> Read(string key, CancellationToken ct);
    Task Delete(string key, CancellationToken ct);
}
public interface IAvatarImageProcessor
{
    Task<byte[]> Process(Stream input, string fileName, string contentType, CancellationToken ct);
}
public sealed class AvatarInvalidException(string message) : Exception(message);
public sealed class AvatarBusyException : Exception;
public sealed class AvatarDeniedException : Exception;

public static class AvatarRules
{
    public const int MaxBytes = 2 * 1024 * 1024, MaxDimension = 4096, MaxPixels = 4 * 1024 * 1024, OutputSize = 256;
    public const string Help = "Ảnh JPG hoặc PNG, tối đa 2 MB.";
    public static bool ValidLength(long length) => length is > 0 and <= MaxBytes;
    public static bool ValidDimensions(int width, int height) => width > 0 && height > 0 && width <= MaxDimension && height <= MaxDimension && (long)width * height <= MaxPixels;
    public static bool ValidKey(string? key) => key is { Length: 36 } && key.EndsWith(".jpg", StringComparison.Ordinal)
        && key.AsSpan(0, 32).IndexOfAnyExcept("0123456789abcdef") < 0;
    public static bool ValidType(string fileName, string contentType)
    {
        var ext = Path.GetExtension(fileName);
        return contentType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase) && (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
            || contentType.Equals("image/png", StringComparison.OrdinalIgnoreCase) && ext.Equals(".png", StringComparison.OrdinalIgnoreCase);
    }
    public static string Version(string? concurrencyStamp) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(concurrencyStamp ?? "")));
    public static bool Same(string? a, string? b) => !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b)
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));
}
