using System.Security.Claims;

namespace PetHotel.Web.Security.Auth;

public static class RoleLanding
{
    public static string For(ClaimsPrincipal principal) => For(principal.FindFirstValue(ClaimTypes.Role));
    public static string For(string? role) => role switch
    {
        "CUSTOMER" => "/Home/Customer",
        "STAFF" => "/Home/Staff",
        "ADMIN" => "/Home/Admin",
        _ => "/Account/AccessDenied"
    };
}
