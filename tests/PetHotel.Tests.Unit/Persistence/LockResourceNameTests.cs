using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PetHotel.Infrastructure;
using PetHotel.Infrastructure.Persistence.Locking;

namespace PetHotel.Tests.Unit.Persistence;

public sealed class LockResourceNameTests
{
    [Fact]
    public void Resource_Names_Keep_Lowercase_Prefix_And_Uppercase_Guid_D_Suffix()
    {
        Assert.Equal("pethotel:inventory", ApplicationLockResource.Inventory.Name);
        Assert.Equal("pethotel:admin-invariant", ApplicationLockResource.AdminInvariant.Name);

        var promoId = Guid.Parse("a1b2c3d4-e5f6-4789-abcd-0123456789ef");
        var promoLock = ApplicationLockResource.ForPromotion(promoId);
        Assert.Equal("pethotel:promo:A1B2C3D4-E5F6-4789-ABCD-0123456789EF", promoLock.Name);

        var userId = Guid.Parse("f0e1d2c3-b4a5-4987-9fed-cba987654321");
        var consentLock = ApplicationLockResource.ForUserConsent(userId);
        Assert.Equal("pethotel:consent:F0E1D2C3-B4A5-4987-9FED-CBA987654321", consentLock.Name);

        Assert.Throws<ArgumentException>(() => ApplicationLockResource.ForPromotion(Guid.Empty));
        Assert.Throws<ArgumentException>(() => ApplicationLockResource.ForUserConsent(Guid.Empty));
    }

    [Fact]
    public void OrderCanonically_Sorts_Inventory_First_Then_Promo_Sorted_Guid_Without_Duplicates()
    {
        var promoHigh = ApplicationLockResource.ForPromotion(Guid.Parse("ffffffff-ffff-4fff-8fff-ffffffffffff"));
        var promoLow = ApplicationLockResource.ForPromotion(Guid.Parse("00000001-0000-4000-8000-000000000001"));
        var consent = ApplicationLockResource.ForUserConsent(Guid.Parse("22222222-2222-4222-8222-222222222222"));

        var ordered = ApplicationLockResource.OrderCanonically(
        [
            consent,
            promoHigh,
            ApplicationLockResource.Inventory,
            promoLow,
            ApplicationLockResource.AdminInvariant,
            promoLow
        ]);

        Assert.Equal(
            [
                ApplicationLockResource.Inventory,
                ApplicationLockResource.AdminInvariant,
                promoLow,
                promoHigh,
                consent
            ],
            ordered);
    }

    [Fact]
    public void ApplicationLockResult_Maps_All_Return_Codes_Per_Arch_4_8_And_Never_Returns_409()
    {
        var granted0 = ApplicationLockResult.Granted("pethotel:inventory", 0);
        Assert.True(granted0.IsAcquired);
        Assert.Equal(ApplicationLockOutcomeStatus.AcquiredImmediately, granted0.Status);
        Assert.Null(granted0.HttpStatusCode);

        var granted1 = ApplicationLockResult.Granted("pethotel:inventory", 1);
        Assert.True(granted1.IsAcquired);
        Assert.Equal(ApplicationLockOutcomeStatus.AcquiredAfterWait, granted1.Status);

        var timeout = ApplicationLockResult.FromFailureCode("pethotel:inventory", -1);
        Assert.False(timeout.IsAcquired);
        Assert.Equal(503, timeout.HttpStatusCode);
        Assert.Equal(ApplicationLockResult.TimeoutErrorCode, timeout.ErrorCode);
        Assert.True(timeout.IsRetryable);

        var cancelled = ApplicationLockResult.FromFailureCode("pethotel:inventory", -2);
        Assert.False(cancelled.IsAcquired);
        Assert.Equal(499, cancelled.HttpStatusCode);
        Assert.Equal(ApplicationLockResult.CancelledErrorCode, cancelled.ErrorCode);
        Assert.False(cancelled.IsRetryable);

        var deadlock = ApplicationLockResult.FromFailureCode("pethotel:inventory", -3);
        Assert.False(deadlock.IsAcquired);
        Assert.Equal(503, deadlock.HttpStatusCode);
        Assert.Equal(ApplicationLockResult.DeadlockErrorCode, deadlock.ErrorCode);
        Assert.True(deadlock.IsRetryable);

        var contractErr = ApplicationLockResult.FromFailureCode("pethotel:inventory", -999);
        Assert.False(contractErr.IsAcquired);
        Assert.Equal(500, contractErr.HttpStatusCode);
        Assert.Equal(ApplicationLockResult.ContractErrorCode, contractErr.ErrorCode);
        Assert.False(contractErr.IsRetryable);
    }

    [Fact]
    public async Task AcquireAsync_Without_Active_Transaction_Fails_Closed_With_ContractError_And_Scoped_DI_Resolves()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PetHotelDb"] = "Server=127.0.0.1,14334;Database=PetHotel;User Id=pethotel_app;Password=di-test-only;Encrypt=False"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddInfrastructure(configuration);

        await using var provider = services.BuildServiceProvider();
        await using var scope1 = provider.CreateAsyncScope();
        await using var scope2 = provider.CreateAsyncScope();

        var manager1 = scope1.ServiceProvider.GetRequiredService<IApplicationLockManager>();
        var manager1SameScope = scope1.ServiceProvider.GetRequiredService<IApplicationLockManager>();
        var manager2 = scope2.ServiceProvider.GetRequiredService<IApplicationLockManager>();

        Assert.Same(manager1, manager1SameScope);
        Assert.NotSame(manager1, manager2);

        var result = await manager1.AcquireAsync(ApplicationLockResource.Inventory);
        Assert.False(result.IsAcquired);
        Assert.Equal(-999, result.ReturnCode);
        Assert.Equal(ApplicationLockOutcomeStatus.ContractError, result.Status);
        Assert.Equal(500, result.HttpStatusCode);
    }
}
