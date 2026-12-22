using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class PlanControllerNotFoundTests
{
    private readonly ITripService _trips = Substitute.For<ITripService>();
    private readonly PlanController _controller;

    public PlanControllerNotFoundTests()
    {
        var db = TestDb.Create();
        var planService = new PlanService(
            _trips,
            new DayPlanningService(Substitute.For<IVisitScheduler>(), Substitute.For<ITravelTimeEstimator>()),
            Substitute.For<ITripVersionService>(),
            db);
        _controller = new PlanController(planService, new TripVersionService(db));
    }

    [Fact]
    public async Task GetAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        var result = await _controller.GetAsync(Guid.NewGuid());

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task HistoryAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        var result = await _controller.HistoryAsync(Guid.NewGuid());

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task RestoreAsync_WhenTheTripIsMissing_ReturnsNotFound()
    {
        _trips.FindTripByIdForUpdateAsync(Arg.Any<Guid>()).Returns((Trip?)null);

        var result = await _controller.RestoreAsync(Guid.NewGuid(), 1);

        Assert.IsType<NotFoundObjectResult>(result);
    }
}