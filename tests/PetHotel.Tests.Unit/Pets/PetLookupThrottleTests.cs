using PetHotel.Infrastructure.Application.Pets;

namespace PetHotel.Tests.Unit.Pets;

public sealed class PetLookupThrottleTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026,11,6,0,0,0,TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
    [Fact]
    public void ThirtyLookupsAreAllowedAndWindowReopensAtExactBoundary()
    {
        var clock=new Clock();var throttle=new PetLookupThrottle(clock);var actor=Guid.NewGuid();
        for(var i=0;i<30;i++)Assert.Equal(0,throttle.RetryAfter(actor));
        Assert.Equal(60,throttle.RetryAfter(actor));clock.Now=clock.Now.AddSeconds(59);Assert.Equal(1,throttle.RetryAfter(actor));
        clock.Now=clock.Now.AddSeconds(1);Assert.Equal(0,throttle.RetryAfter(actor));
    }
    [Fact]
    public void ActorsHaveIndependentBudgetsAndInvalidIdentityIsDenied()
    {
        var throttle=new PetLookupThrottle(new Clock());var actor=Guid.NewGuid();
        for(var i=0;i<30;i++)Assert.Equal(0,throttle.RetryAfter(actor));
        Assert.Equal(60,throttle.RetryAfter(actor));Assert.Equal(0,throttle.RetryAfter(Guid.NewGuid()));Assert.Equal(60,throttle.RetryAfter(Guid.Empty));
    }
    [Fact]
    public void CacheIsBoundedAndExpiredEntriesCanBeReused()
    {
        var clock=new Clock();var throttle=new PetLookupThrottle(clock);
        for(var i=0;i<1024;i++)Assert.Equal(0,throttle.RetryAfter(Guid.NewGuid()));
        Assert.Equal(60,throttle.RetryAfter(Guid.NewGuid()));clock.Now=clock.Now.AddMinutes(1);Assert.Equal(0,throttle.RetryAfter(Guid.NewGuid()));
    }
}
