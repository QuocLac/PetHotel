namespace PetHotel.Web.Models.Account;

public sealed record EmailConfirmationPage(Guid UserId, string? Result, bool? Verified = null);
