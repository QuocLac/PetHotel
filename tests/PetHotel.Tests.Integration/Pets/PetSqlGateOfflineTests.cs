using Microsoft.Data.SqlClient;
using PetHotel.Tests.Integration.Persistence;

namespace PetHotel.Tests.Integration.Pets;

public sealed class PetSqlGateOfflineTests
{
    private const string Marker = "1257c78e-3ca4-4a3d-8bb2-d296b51464a7";
    private static SqlIsolationSettings Settings(int port) => new(
        $"Server=127.0.0.1,{port};Database=PetHotel;User Id=pethotel_app;Password=offline-placeholder;Encrypt=False",
        null, "true", Marker, null, null);
    [Theory]
    [InlineData(1433)]
    [InlineData(14333)]
    [InlineData(14334)]
    [InlineData(14336)]
    public void PetGuardRejectsEveryNonCloneEndpointBeforeOpeningConnection(int port) =>
        Assert.Throws<InvalidOperationException>(() => PetSqlFixture.ValidateCloneEndpoint(Settings(port)));
    [Fact]
    public void PetGuardAcceptsOnlyCloneAndDisablesPoolingAndRecovery()
    {
        var canonical = new SqlConnectionStringBuilder(PetSqlFixture.ValidateCloneEndpoint(Settings(14335)));
        Assert.Equal("tcp:127.0.0.1,14335", canonical.DataSource);
        Assert.Equal("PetHotel", canonical.InitialCatalog); Assert.Equal("pethotel_app", canonical.UserID);
        Assert.False(canonical.Pooling); Assert.Equal(0, canonical.ConnectRetryCount);
    }
    [Fact]
    public void PetGuardRejectsMissingOptInMarkerAndMaintenancePrincipal()
    {
        Assert.Throws<InvalidOperationException>(() => PetSqlFixture.ValidateCloneEndpoint(Settings(14335) with { AllowOptInFlag = null }));
        Assert.Throws<InvalidOperationException>(() => PetSqlFixture.ValidateCloneEndpoint(Settings(14335) with { ExpectedMarkerId = null }));
        Assert.Throws<InvalidOperationException>(() => PetSqlFixture.ValidateCloneEndpoint(Settings(14335) with { RuntimeConnectionString = "Server=127.0.0.1,14335;Database=PetHotel;User Id=sa;Password=offline-placeholder;Encrypt=False" }));
    }
}
