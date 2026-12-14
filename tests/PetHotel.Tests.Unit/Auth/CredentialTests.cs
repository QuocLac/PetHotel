using PetHotel.Infrastructure.Application.Auth;
namespace PetHotel.Tests.Unit.Auth;

public sealed class CredentialTests
{
    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void PasswordBounds(int length, bool accepted) => Assert.Equal(accepted, Credentials.Strong("aA1" + new string('x', length - 3)));
    [Theory]
    [InlineData("        ")]
    [InlineData("ONLYUPPER123")]
    [InlineData("onlylower123")]
    [InlineData("BothWithoutDigit")]
    public void MissingAsciiClass(string password) => Assert.False(Credentials.Strong(password));
    [Fact]
    public void CanonicalEmailIsTrimmedBoundedAndNeverTruncated()
    {
        var email = new string('a', 249) + "@b.co";
        Assert.Equal(254, email.Length);
        Assert.Equal(email.ToUpperInvariant(), Credentials.Email(" " + email + " "));
        Assert.Null(Credentials.Email("a" + email));
        Assert.Null(Credentials.Email("a b@c.vn"));
        Assert.Equal("HÒA@EXAMPLE.VN", Credentials.Email(" hòa@example.vn "));
    }
}
