using System.Net;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.Admin;
using PetHotel.Tests.Integration.Admin;
using PetHotel.Tests.Integration.Auth;

namespace PetHotel.Tests.Integration.Grooming;

public sealed class GroomingRoutesTests
{
    [Theory]
    [InlineData("CUSTOMER", "/Customer/Grooming", "/Staff/Grooming")]
    [InlineData("STAFF", "/Staff/Grooming", "/Customer/Grooming")]
    [InlineData("ADMIN", "/Admin/Grooming", "/Customer/Grooming")]
    public async Task WorkspaceRoutesKeepRoleAndAntiforgeryRequirements(string role, string own, string other)
    {
        await using var host = new AuthHost(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.Replace(ServiceDescriptor.Singleton<IAdminService>(new AdminReadStub()));
        });
        host.Accounts.User = host.Accounts.User with { Role = role };
        using var browser = host.Browser();

        using var challenge = await browser.Send(HttpMethod.Get, own);
        Assert.Equal(HttpStatusCode.Redirect, challenge.StatusCode);
        Assert.Contains("/Account/Login", challenge.Headers.Location?.OriginalString);

        await browser.Login();

        using var ownRoute = await browser.Send(HttpMethod.Get, $"{own}?date=invalid");
        Assert.Equal(HttpStatusCode.BadRequest, ownRoute.StatusCode);

        using var otherRoute = await browser.Send(HttpMethod.Get, $"{other}?date=invalid");
        Assert.Equal(HttpStatusCode.Redirect, otherRoute.StatusCode);
        Assert.Contains("/Account/AccessDenied", otherRoute.Headers.Location?.OriginalString);

        using var noToken = await browser.Send(HttpMethod.Post, $"{own}/{Guid.NewGuid()}/Action",
            new() { ["Action"] = "Cancel" });
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
    }
}
