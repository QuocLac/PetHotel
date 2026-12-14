namespace PetHotel.Web.Models.Account;

public sealed record GoogleSignInPage(string Label, string? ReturnUrl = null);
public sealed record GoogleEnrollPage(string Email, string FullName, string PrivacyVersion, string PrivacyText);
public sealed record GoogleLinkPage(string Email);
public sealed record GoogleConnectionPage(bool Linked, bool HasPassword);
