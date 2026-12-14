using PetHotel.Infrastructure.Application.Pets;
using PetHotel.Infrastructure.Application.Profiles;

namespace PetHotel.Infrastructure.Integrations.Media;

// Uses the already hardened private-file store; never exposes storage keys in URLs.
public sealed class LocalPetMediaStore : IPetMediaStore
{
    private readonly LocalAvatarStore files;
    public LocalPetMediaStore(string? root, bool development, string contentRoot)
    {
        if (!string.IsNullOrWhiteSpace(root))
        {
            root = Path.GetFullPath(root);
            var web = Path.GetFullPath(Path.Combine(contentRoot, "wwwroot"));
            if (Inside(web, root) || !development && Inside(Path.GetFullPath(contentRoot), root))
                throw new InvalidOperationException("Pet media storage must be private and persistent.");
        }
        files = new(new(root, development));
    }
    private static bool Inside(string parent, string path)
    {
        var relative = Path.GetRelativePath(parent, path);
        return relative == "." || relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !Path.IsPathFullyQualified(relative);
    }
    private static string[] Keys(string reference)
    {
        var keys = reference.Split('|');
        if (keys.Length != 2 || keys.Any(k => !AvatarRules.ValidKey(k)) || keys[0] == keys[1]) throw new IOException("Invalid pet media reference.");
        return keys;
    }
    public async Task<string> Write(ProcessedPetPhoto photo, CancellationToken ct)
    {
        string? first = null;
        try { first = await files.Write(photo.Image, ct); return first + "|" + await files.Write(photo.Thumbnail, ct); }
        catch { if (first is not null) await files.Delete(first, CancellationToken.None); throw; }
    }
    public Task<byte[]?> Read(string reference, bool thumbnail, CancellationToken ct) => files.Read(Keys(reference)[thumbnail ? 1 : 0], ct);
    public async Task Delete(string reference, CancellationToken ct)
    { foreach (var key in Keys(reference)) await files.Delete(key, ct); }
}
