using Microsoft.Extensions.Logging;
using NSubstitute;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class BudgetServiceBranchTests
{
    private readonly ITripService _trips = Substitute.For<ITripService>();
    private readonly ITripVersionService _versions = Substitute.For<ITripVersionService>();

    [Fact]
    public async Task AddExpenseAsync_WhenTheTripIsMissing_ReturnsTripNotFound()
    {
        _trips.FindTripByCodeForUpdateAsync("NOPE").Returns((Trip?)null);
        var service = new BudgetService(_trips, _versions);

        var error = await service.AddExpenseAsync("NOPE", 10m, "Food", Guid.NewGuid());

        Assert.Equal("Trip not found", error);
    }

    [Fact]
    public async Task SetLimitsAsync_WithAnInjectedLogger_StillReportsAMissingTrip()
    {
        _trips.FindTripByCodeForUpdateAsync("NOPE").Returns((Trip?)null);
        var service = new BudgetService(_trips, _versions, logger: Substitute.For<ILogger<BudgetService>>());

        var (found, _) = await service.SetLimitsAsync("NOPE", new() { ["Food"] = 1m });

        Assert.False(found);
    }
}