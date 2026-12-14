using PetHotel.Infrastructure.Application.Profiles;

namespace PetHotel.Infrastructure.Integrations.Media;

public sealed record AvatarStorageOptions(string? Root, bool MayCreate = false);

// Private files: served only by the authenticated Avatar controller, never static middleware.
public sealed class LocalAvatarStore(AvatarStorageOptions options) : IAvatarStore
{
    private string Root()
    {
        if (string.IsNullOrWhiteSpace(options.Root) || !Path.IsPathFullyQualified(options.Root))
            throw new IOException("Private avatar storage is not configured.");
        var root = Path.GetFullPath(options.Root);
        CheckParents(root);
        if (options.MayCreate) Directory.CreateDirectory(root);
        if (!Directory.Exists(root)) throw new IOException("Private avatar directory is not provisioned.");
        CheckParents(root);
        return root;
    }
    private static void CheckParents(string path)
    {
        for (var dir = new DirectoryInfo(path); dir is not null; dir = dir.Parent)
            if (dir.LinkTarget is not null || dir.Exists && (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked avatar storage is not allowed.");
    }
    private string Resolve(string key)
    {
        if (!AvatarRules.ValidKey(key)) throw new IOException("Invalid avatar reference.");
        var path = Path.Combine(Root(), key);
        var file = new FileInfo(path);
        if (file.LinkTarget is not null || file.Exists && (file.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked avatar files are not allowed.");
        return path;
    }
    public async Task<string> Write(byte[] image, CancellationToken ct)
    {
        var key = Guid.NewGuid().ToString("N") + ".jpg";
        var path = Resolve(key);
        var created = false;
        try
        {
            await using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16384, FileOptions.Asynchronous))
            { created = true; await stream.WriteAsync(image, ct); await stream.FlushAsync(ct); }
            return key;
        }
        catch { if (created) File.Delete(path); throw; }
    }
    public async Task<byte[]?> Read(string key, CancellationToken ct)
    {
        var path = Resolve(key);
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 16384, FileOptions.Asynchronous);
            if (!AvatarRules.ValidLength(stream.Length)) throw new IOException("Invalid stored avatar size.");
            using var output = new MemoryStream(); await stream.CopyToAsync(output, ct); return output.ToArray();
        }
        catch (FileNotFoundException) { return null; }
    }
    public Task Delete(string key, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); File.Delete(Resolve(key)); return Task.CompletedTask; }
}
