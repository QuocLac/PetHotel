using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace PetHotel.Tests.Integration.Auth;

[Authorize]
public sealed class ProtectedProbeController : ControllerBase
{
    [HttpGet("/test-auth/protected")]
    public IActionResult Probe() => Ok("protected action reached");
}
