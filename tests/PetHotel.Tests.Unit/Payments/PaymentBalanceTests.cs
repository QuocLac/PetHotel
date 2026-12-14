using PetHotel.Infrastructure.Application.Payments;

namespace PetHotel.Tests.Unit.Payments;

public sealed class PaymentBalanceTests
{
    [Theory]
    [InlineData(0, 1_000_000, "DEPOSIT_PENDING")]
    [InlineData(100_000, 900_000, "PARTIALLY_PAID")]
    [InlineData(300_000, 700_000, "DEPOSIT_PAID")]
    [InlineData(800_000, 200_000, "PARTIALLY_PAID")]
    [InlineData(1_000_000, 0, "PAID_IN_FULL")]
    public void ConfirmedReceiptsDetermineDebtAndPaymentStatus(int received, int due, string status)
    {
        var balance = new PaymentBalance(1_000_000, 300_000, received, 0, 0, 0);
        Assert.Equal(due, balance.Outstanding);
        Assert.Equal(status, balance.Status);
    }

    [Fact]
    public void PendingTransferReservesRoomForCollectionWhileRefundReopensTheBalance()
    {
        var balance = new PaymentBalance(1_000_000, 300_000, 150_000, 50_000, 250_000, 100_000);
        Assert.Equal(900_000, balance.Outstanding);
        Assert.Equal(650_000, balance.Available);
        Assert.Equal(200_000, balance.DepositOutstanding);
        Assert.Equal(200_000, balance.DepositUnderReview);
        Assert.Equal(0, balance.AvailableDeposit);
        Assert.Equal(700_000, balance.BalanceAfterDeposit);
    }

    [Theory]
    [InlineData(0, 80_000, "REFUND_PENDING")]
    [InlineData(40_000, 40_000, "REFUND_PENDING")]
    [InlineData(80_000, 0, "PAID_IN_FULL")]
    public void APriceReductionKeepsSettlementOpenUntilTheExcessIsRefunded(int refunded, int excess, string status)
    {
        var balance = new PaymentBalance(1_000_000, 300_000, 1_080_000, refunded, 0, 0);
        Assert.Equal(0, balance.Outstanding);
        Assert.Equal(0, balance.Available);
        Assert.Equal(excess, balance.Overpaid);
        Assert.Equal(status, balance.Status);
    }
}
