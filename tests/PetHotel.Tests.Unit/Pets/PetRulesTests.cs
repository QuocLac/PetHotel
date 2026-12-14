using PetHotel.Infrastructure.Application.Pets;

namespace PetHotel.Tests.Unit.Pets;

public sealed class PetRulesTests
{
    private static readonly DateOnly Today = new(2026, 11, 6);
    private static PetInput Valid => new("  Bé Mây  ", "DOG", "UNKNOWN", 4.25m);
    [Fact]
    public void MinimumPetWithoutContactIsValid()
    {
        Assert.Empty(PetRules.Validate(Valid, Today));
        Assert.Null(Valid.PreferredContactId);
        Assert.Equal("BÉ MÂY", PetRules.NormalizedName(Valid.Name!));
    }
    [Theory]
    [InlineData("zero", "0")]
    [InlineData("negative", "-0.01")]
    [InlineData("too-heavy", "150.01")]
    [InlineData("extra-decimal", "5.001")]
    public void InvalidWeightHasFieldError(string caseId, string raw)
    {
        Assert.NotEmpty(caseId);
        var input = Valid with { WeightKg = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture) };
        Assert.Contains("WeightKg", PetRules.Validate(input, Today).Keys);
    }
    [Theory]
    [InlineData("0.01")]
    [InlineData("150")]
    [InlineData("8.50")]
    public void WeightBoundariesAreAccepted(string raw) => Assert.Empty(PetRules.Validate(Valid with
        { WeightKg = decimal.Parse(raw, System.Globalization.CultureInfo.InvariantCulture) }, Today));
    [Fact] public void MissingWeightIsRejected() => Assert.Contains("WeightKg", PetRules.Validate(Valid with { WeightKg = null }, Today).Keys);
    [Theory]
    [InlineData("DOG", "MALE")]
    [InlineData("CAT", "FEMALE")]
    [InlineData("DOG", "UNKNOWN")]
    public void PermittedDiscriminatorsAreAccepted(string species, string sex) => Assert.Empty(PetRules.Validate(Valid with { Species = species, Sex = sex }, Today));
    [Theory]
    [InlineData("dog", "MALE", "Species")]
    [InlineData("RABBIT", "FEMALE", "Species")]
    [InlineData("CAT", "OTHER", "Sex")]
    [InlineData("", "", "Species")]
    public void InvalidDiscriminatorNamesItsField(string species, string sex, string field) => Assert.Contains(field, PetRules.Validate(Valid with { Species = species, Sex = sex }, Today).Keys);
    [Fact]
    public void NameAndOptionalLengthsMatchSchema()
    {
        Assert.Empty(PetRules.Validate(Valid with { Name = new('N', 100), Breed = new('B', 100), CoatColor = new('C', 80), MicrochipNumber = new('M', 50) }, Today));
        var errors = PetRules.Validate(Valid with { Name = new('N', 101), Breed = new('B', 101), CoatColor = new('C', 81), MicrochipNumber = new('M', 51) }, Today);
        Assert.Equal(new[] { "Breed", "CoatColor", "MicrochipNumber", "Name" }, errors.Keys.Order().ToArray());
        Assert.Contains("Name", PetRules.Validate(Valid with { Name = "  " }, Today).Keys);
    }
    [Fact]
    public void ControlCharactersCannotEnterPetText()
    {
        Assert.Contains("Name", PetRules.Validate(Valid with { Name = "Bé" + (char)0x0c }, Today).Keys);
        Assert.Contains("Breed", PetRules.Validate(Valid with { Breed = "Corgi\n" }, Today).Keys);
    }
    [Fact]
    public void BirthDateAndAgeAreExclusiveAndUseBusinessDay()
    {
        Assert.Empty(PetRules.Validate(Valid with { BirthDate = Today }, Today));
        Assert.Empty(PetRules.Validate(Valid with { EstimatedAgeMonths = 0 }, Today));
        Assert.Contains("BirthDate", PetRules.Validate(Valid with { BirthDate = Today.AddDays(1) }, Today).Keys);
        Assert.Contains("EstimatedAgeMonths", PetRules.Validate(Valid with { EstimatedAgeMonths = -1 }, Today).Keys);
        Assert.Contains("EstimatedAgeMonths", PetRules.Validate(Valid with { BirthDate = Today, EstimatedAgeMonths = 3 }, Today).Keys);
        Assert.Equal(new DateOnly(2026, 11, 7), PetRules.BusinessDay(new DateTimeOffset(2026, 11, 6, 17, 0, 0, TimeSpan.Zero)));
        Assert.Equal(Today, PetRules.BusinessDay(new DateTimeOffset(2026, 11, 6, 16, 59, 59, TimeSpan.Zero)));
    }
    [Theory]
    [InlineData("minimum", "12345678", "12345678")]
    [InlineData("maximum", "+123456789012345", "+123456789012345")]
    [InlineData("separators", "+84 (901) 234-567", "+84901234567")]
    public void ContactPhoneNormalizesPermittedSyntax(string caseId, string raw, string expected)
    {
        Assert.NotEmpty(caseId); Assert.True(PetRules.Phone(raw, true, out var actual)); Assert.Equal(expected, actual);
    }
    [Theory]
    [InlineData("short", "1234567")]
    [InlineData("long", "1234567890123456")]
    [InlineData("embedded-plus", "123+456789")]
    [InlineData("two-plus", "++84901234567")]
    [InlineData("letters", "0901234567ext1")]
    [InlineData("unicode-digits", "０９０１２３４５６７")]
    public void ContactPhoneRejectsInvalidSyntax(string caseId, string raw)
    { Assert.NotEmpty(caseId); Assert.False(PetRules.Phone(raw, true, out _)); }
    [Fact]
    public void ContactRequiresIdentityAndPrimaryPhoneButAllowsMultilineNotes()
    {
        Assert.Empty(PetRules.Validate(new ContactInput("Nguyễn Ánh", "Người thân", "0901234567", null, "Gọi trước\nkhi cần")));
        var errors = PetRules.Validate(new ContactInput("", "", "", "123", new string('x', 501)));
        Assert.Equal(new[] { "AlternatePhone", "FullName", "Notes", "PhoneNumber", "Relationship" }, errors.Keys.Order().ToArray());
        Assert.True(PetRules.Phone(null, false, out var optional)); Assert.Null(optional);
        Assert.False(PetRules.Phone(null, true, out _));
    }
    [Fact]
    public void ContactLengthsRespectExactSchemaBoundaries()
    {
        Assert.Empty(PetRules.Validate(new ContactInput(new('N', 150), new('R', 80), "12345678", Notes: new('X', 500))));
        var errors = PetRules.Validate(new ContactInput(new('N', 151), new('R', 81), "12345678"));
        Assert.Contains("FullName", errors.Keys); Assert.Contains("Relationship", errors.Keys);
    }
    [Fact]
    public void VersionsRejectStaleMalformedAndWrongLengthTokens()
    {
        var current = new byte[] { 0, 0, 0, 0, 0, 0, 1, 9 };
        Assert.True(PetRules.SameVersion("AAAAAAAAAQk=", current));
        Assert.False(PetRules.SameVersion("AAAAAAAAAQg=", current));
        Assert.False(PetRules.SameVersion("invalid", current));
        Assert.False(PetRules.SameVersion(null, current));
        Assert.False(PetRules.SameVersion("AQ==", current));
        Assert.False(PetRules.SameVersion("AAAAAAAAAQk=", []));
    }
    [Fact]
    public void GeneratedCodeIsBoundedUniqueAndNotClientOwned()
    {
        var generator = new PetCodeGenerator();
        var a = generator.Next(); var b = generator.Next();
        Assert.StartsWith("PET-", a); Assert.Equal(28, a.Length); Assert.NotEqual(a, b);
        Assert.True(PetRules.Code(a)); Assert.False(PetRules.Code("PET-%")); Assert.False(PetRules.Code("PET-*"));
        Assert.False(PetRules.Code(new string('P', 33))); Assert.False(PetRules.Code("PET-A "));
        Assert.Equal(3, PetRules.CodeAttempts);
    }
    [Theory]
    [InlineData(false, false, false, "ARCHIVED")]
    [InlineData(true, false, false, "MISSING_CONTACT")]
    [InlineData(true, true, false, "INVALID_CONTACT")]
    [InlineData(true, true, true, "CONTACT_READY")]
    public void ReadinessNeverClaimsBookingSubmission(bool active, bool hasContact, bool valid, string expected)
        => Assert.Equal(expected, PetRules.Readiness(active, hasContact ? Guid.NewGuid() : null, valid));
    [Fact]
    public void ExactLookupPreservesLegacyLiteralCodesWithoutPatternSearch()
    {
        Assert.True(PetRules.ExactCode("PET_001")); Assert.True(PetRules.ExactCode("VN.MÃ-01"));
        Assert.False(PetRules.ExactCode("PET-%")); Assert.False(PetRules.ExactCode("PET-*"));
        Assert.False(PetRules.ExactCode(" PET-001")); Assert.False(PetRules.ExactCode(new string('x',33)));
    }
    [Fact]
    public void PrivilegedReasonAndStampAreValidatedWithoutDisclosure()
    {
        var a = new PetActor(Guid.NewGuid(), "stamp", "ADMIN", "correlation", "Hỗ trợ theo yêu cầu");
        Assert.True(PetRules.Reason(a)); Assert.False(PetRules.Reason(a with { Reason = " " }));
        Assert.False(PetRules.Reason(a with { Reason = new string('X', 501) }));
        Assert.True(PetRules.SameStamp("stamp", "stamp")); Assert.False(PetRules.SameStamp("stamp", "other"));
        Assert.False(PetRules.SameStamp(null, null));
    }
}
