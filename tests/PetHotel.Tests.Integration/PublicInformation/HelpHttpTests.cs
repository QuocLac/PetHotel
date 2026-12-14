using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetHotel.Infrastructure.Application.PublicInformation;
using PetHotel.Tests.Integration.Auth;
using PetHotel.Web.Models.Help;

namespace PetHotel.Tests.Integration.PublicInformation;

public sealed class HelpHttpTests
{
    [Fact]
    public void SearchMatchesVietnameseWithoutAccents()
    {
        Assert.True(HelpCatalog.Matches("dat lich", "Đặt lịch Spa"));
        Assert.False(HelpCatalog.Matches("xyz", "Đặt lịch Spa"));
    }

    [Fact]
    public async Task PublicHelpCanSearchAndLinkToActualServicePages()
    {
        await using var host = new AuthHost(s => s.Replace(
            ServiceDescriptor.Scoped<IPublicInformationReader>(_ => new InformationStub())));
        using var browser = host.Browser();
        using var response = await browser.Send(HttpMethod.Get, "/Help?q=spa");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Spa", html);
        Assert.Contains("/Grooming", html);
        using var bad = await browser.Send(HttpMethod.Get, "/Help?q=" + new string('a',101));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }
}
