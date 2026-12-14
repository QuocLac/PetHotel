using PetHotel.Infrastructure.Persistence;

namespace PetHotel.Tests.Unit;

public sealed class PetHotelConnectionTests
{
    [Fact]
    public void WindowsAuthenticationForPetHotelIsPreserved()
    {
        const string value = "Server=.;Database=PetHotel;Integrated Security=True";
        Assert.Equal(value, PetHotelConnection.Validate(value));
    }

    [Fact]
    public void StagingRequiresSeparateDatabaseAndDedicatedLogin()
    {
        const string value = "Server=.;Database=PetHotel_Staging;User Id=pethotel_staging_app;Password=fixture-only";
        Assert.Equal(value, PetHotelConnection.Validate(value, staging: true));
        Assert.Throws<InvalidOperationException>(() => PetHotelConnection.Validate(value));
        Assert.Throws<InvalidOperationException>(() => PetHotelConnection.Validate(value.Replace("PetHotel_Staging", "PetHotel"), staging: true));
        Assert.Throws<InvalidOperationException>(() => PetHotelConnection.Validate("Server=.;Database=PetHotel_Staging;Integrated Security=True", staging: true));
        Assert.Throws<InvalidOperationException>(() => PetHotelConnection.Validate(value.Replace("pethotel_staging_app", "sa"), staging: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Server=.;Database=master;Integrated Security=True")]
    [InlineData("Server=.;Database=PetHotel;User Id=SA;Password=not-a-real-secret")]
    [InlineData("Database=PetHotel;Integrated Security=True")]
    [InlineData("InvalidKey=do-not-echo-this")]
    public void UnsafeOrInvalidConfigurationIsRejectedWithoutEchoingInput(string? value)
    {
        var error = Assert.Throws<InvalidOperationException>(() => PetHotelConnection.Validate(value));
        Assert.DoesNotContain("not-a-real-secret", error.Message);
        Assert.DoesNotContain("do-not-echo-this", error.Message);
        Assert.Null(error.InnerException);
    }
}
