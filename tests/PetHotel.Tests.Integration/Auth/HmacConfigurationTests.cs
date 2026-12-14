using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace PetHotel.Tests.Integration.Auth;

public sealed class HmacConfigurationTests
{
    [Theory]
    [InlineData(null, "test")]
    [InlineData("not-base64", "test")]
    [InlineData("AQ==", "test")]
    [InlineData("valid", null)]
    [InlineData("valid", "version-too-long-17")]
    public void MissingOrInvalidExternalHmacFailsClosed(string? key, string? version)
    {
        if (key == "valid") key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseEnvironment("Development");
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:IpHashKey"] = key,
                ["Auth:IpHashKeyVersion"] = version,
                ["ConnectionStrings:PetHotelDb"] = "Server=127.0.0.1,1;Database=PetHotel;Integrated Security=True",
                ["Http:RedirectToHttps"] = "false"
            }));
        });
        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Configure Auth:IpHashKey", error.Message);
        if (key is not null) Assert.DoesNotContain(key, error.Message);
    }
}
