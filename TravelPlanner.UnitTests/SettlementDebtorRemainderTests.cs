using NSubstitute;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class SettlementDebtorRemainderTests
{
    [Fact]
    public void SimplifyDebts_WhenOneDebtorOwesSeveralCreditors_PaysTheLargestCreditorFirst()
    {
        var service = new SettlementService(Substitute.For<IBudgetService>(), Substitute.For<ITripService>());
        var debtor = Guid.NewGuid();
        var smallCreditor = Guid.NewGuid();
        var bigCreditor = Guid.NewGuid();
        var balances = new Dictionary<Guid, decimal>
        {
            [debtor] = -30m,
            [smallCreditor] = 10m,
            [bigCreditor] = 20m
        };

        var settlements = service.SimplifyDebts(balances);

        Assert.Equal(2, settlements.Count);
        Assert.Equal((debtor, bigCreditor, 20m),
            (settlements[0].FromParticipantId, settlements[0].ToParticipantId, settlements[0].Amount));
        Assert.Equal((debtor, smallCreditor, 10m),
            (settlements[1].FromParticipantId, settlements[1].ToParticipantId, settlements[1].Amount));
    }
}