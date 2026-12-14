using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using PetHotel.Infrastructure.Application.Profiles;

namespace PetHotel.Web.Models.Profile;

public sealed class ProfilePagePresenter(IPersonalProfileService profiles, IDataProtectionProvider protection)
{
    private readonly IDataProtector protector = protection.CreateProtector("PetHotel.Profile.FormVersion.v1");
    public string? Unprotect(ProfileActor actor, string token)
    {
        try
        {
            var value = protector.Unprotect(token);
            var prefix = actor.Id.ToString("D") + "|";
            return value.StartsWith(prefix, StringComparison.Ordinal) && value.Length == prefix.Length + 64
                ? value[prefix.Length..] : null;
        }
        catch (Exception e) when (e is CryptographicException or ArgumentException) { return null; }
    }
    public async Task<PersonalProfilePage?> Build(ProfileActor actor, CancellationToken ct,
        PersonalProfileForm? submitted = null, AvatarForm? submittedAvatar = null, int status = 200)
    {
        var profile = await profiles.Read(actor, ct);
        if (profile is null) return null;
        var personal = submitted ?? new() { FullName = profile.FullName, PhoneNumber = profile.PhoneNumber,
            Version = protector.Protect(actor.Id.ToString("D") + "|" + profile.PersonalVersionDigest) };
        var avatar = new AvatarForm { FullName = profile.FullName, HasAvatar = profile.HasAvatar,
            Version = submittedAvatar?.Version ?? profile.AvatarVersionDigest };
        return new(profile, personal, avatar, submitted is not null && status is 409 or 503,
            submittedAvatar is not null && status is 409 or 503);
    }
}
