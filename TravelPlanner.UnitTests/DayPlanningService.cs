using NSubstitute;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class DayPlanningServiceTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private readonly ITravelTimeEstimator _estimator = Substitute.For<ITravelTimeEstimator>();

    public DayPlanningServiceTests()
    {
        _estimator.EstimateAsync(Arg.Any<GeoLocation>(), Arg.Any<GeoLocation>(), Arg.Any<ScheduleTravelMode>(),
            Arg.Any<DateTime>(), Arg.Any<TimeZoneInfo?>(), Arg.Any<CancellationToken>())
            .Returns(TimeSpan.FromMinutes(15));
    }

    private static readonly DateTime Start = new(2026, 12, 1, 9, 0, 0);
    private static readonly GeoLocation Origin = new(0, 0);

    private static Place CreatePlace(string name, double longitude, double durationHours = 1) => new()
    {
        Name = name,
        Location = new GeoLocation(0, longitude),
        VisitDuration = TimeSpan.FromHours(durationHours)
    };

    private static IVisitScheduler CreateScheduler(Func<Place, bool>? canVisit = null)
    {
        var scheduler = Substitute.For<IVisitScheduler>();
        scheduler
            .TrySchedule(Arg.Any<DateTime>(), Arg.Any<Place>(), out Arg.Any<DateTime>(), out Arg.Any<DateTime>())
            .Returns(call =>
            {
                var arrival = call.ArgAt<DateTime>(0);
                var place = call.ArgAt<Place>(1);
                call[2] = arrival;
                call[3] = arrival + place.VisitDuration;
                return canVisit?.Invoke(place) ?? true;
            });
        return scheduler;
    }

    [Fact]
    public async Task DayPlanAsync_WithoutPlaces_ReturnsEmptyPlanWithoutAskingTheScheduler()
    {
        var scheduler = CreateScheduler();

        var plan = await new DayPlanningService(scheduler, _estimator).DayPlanAsync(new List<Place>(), Origin, Start, ScheduleTravelMode.Walk, null, Token);

        Assert.Empty(plan);
        scheduler.DidNotReceiveWithAnyArgs()
            .TrySchedule(default, default!, out Arg.Any<DateTime>(), out Arg.Any<DateTime>());
    }

    [Fact]
    public async Task DayPlanAsync_VisitsPlacesNearestFirst()
    {
        var service = new DayPlanningService(CreateScheduler(), _estimator);
        var places = new List<Place>
        {
            CreatePlace("Far", 0.3),
            CreatePlace("Near", 0.1),
            CreatePlace("Mid", 0.2)
        };

        var plan = await service.DayPlanAsync(places, Origin, Start, ScheduleTravelMode.Walk, null, Token);

        Assert.Equal(new[] { "Near", "Mid", "Far" }, plan.Select(v => v.Place.Name));
        Assert.Equal(3, _estimator.ReceivedCalls().Count());
    }

    [Fact]
    public async Task DayPlanAsync_VisitsDoNotOverlapAndMoveForwardInTime()
    {
        var service = new DayPlanningService(CreateScheduler(), _estimator);
        var places = new List<Place> { CreatePlace("A", 0.1), CreatePlace("B", 0.2) };

        var plan = await service.DayPlanAsync(places, Origin, Start, ScheduleTravelMode.Walk, null, Token);

        Assert.Equal(2, plan.Count);
        Assert.Equal(Start.AddMinutes(15), plan[0].ArrivalTime);
        Assert.Equal(plan[0].DepartureTime.AddMinutes(15), plan[1].ArrivalTime);
    }

    [Fact]
    public async Task DayPlanAsync_SkipsPlacesTheSchedulerRejects()
    {
        var service = new DayPlanningService(CreateScheduler(place => place.Name != "Closed"), _estimator);
        var places = new List<Place> { CreatePlace("Open", 0.2), CreatePlace("Closed", 0.1) };

        var plan = await service.DayPlanAsync(places, Origin, Start, ScheduleTravelMode.Walk, null, Token);

        var visit = Assert.Single(plan);
        Assert.Equal("Open", visit.Place.Name);
        Assert.Equal(3, _estimator.ReceivedCalls().Count());
    }

    [Fact]
    public async Task DayPlanAsync_WhenNothingCanBeScheduled_ReturnsEmptyPlan()
    {
        var service = new DayPlanningService(CreateScheduler(_ => false), _estimator);

        var plan = await service.DayPlanAsync(new List<Place> { CreatePlace("A", 0.1) }, Origin, Start, ScheduleTravelMode.Walk, null, Token);

        Assert.Empty(plan);
    }

    [Fact]
    public async Task DayPlanAsync_UsesTheTimesReturnedByTheScheduler()
    {
        var scheduler = Substitute.For<IVisitScheduler>();
        var openingTime = new DateTime(2026, 12, 1, 14, 0, 0);
        scheduler
            .TrySchedule(Arg.Any<DateTime>(), Arg.Any<Place>(), out Arg.Any<DateTime>(), out Arg.Any<DateTime>())
            .Returns(call =>
            {
                call[2] = openingTime;
                call[3] = openingTime.AddHours(2);
                return true;
            });

        var plan = await new DayPlanningService(scheduler, _estimator)
            .DayPlanAsync(new List<Place> { CreatePlace("Museum", 0.1) }, Origin, Start, ScheduleTravelMode.Walk, null, Token);

        var visit = Assert.Single(plan);
        Assert.Equal(openingTime, visit.ArrivalTime);
        Assert.Equal(openingTime.AddHours(2), visit.DepartureTime);
    }

    [Fact]
    public async Task DayPlanAsync_DoesNotChangeTheInputList()
    {
        var service = new DayPlanningService(CreateScheduler(), _estimator);
        var places = new List<Place> { CreatePlace("A", 0.1), CreatePlace("B", 0.2) };

        await service.DayPlanAsync(places, Origin, Start, ScheduleTravelMode.Walk, null, Token);

        Assert.Equal(2, places.Count);
    }

    [Theory]
    [InlineData(ScheduleTravelMode.Walk)]
    [InlineData(ScheduleTravelMode.Drive)]
    [InlineData(ScheduleTravelMode.Transit)]
    public async Task DayPlanAsync_RequestsOnlyTheSelectedLegsUsingEachDepartureTime(ScheduleTravelMode mode)
    {
        var service = new DayPlanningService(CreateScheduler(), _estimator);
        var first = CreatePlace("Museum", 0.1);
        var second = CreatePlace("Park", 0.2);
        var zone = mode == ScheduleTravelMode.Transit ? TimeZoneInfo.Utc : null;

        var plan = await service.DayPlanAsync([second, first], Origin, Start, mode, zone, Token);

        Assert.Equal(2, _estimator.ReceivedCalls().Count());
        await _estimator.Received(1).EstimateAsync(Origin, first.Location, mode, Start, zone, Token);
        await _estimator.Received(1).EstimateAsync(first.Location, second.Location, mode, plan[0].DepartureTime, zone, Token);
    }

    [Fact]
    public async Task DayPlanAsync_AtSameLocation_SkipsRouteLookup()
    {
        var service = new DayPlanningService(CreateScheduler(), _estimator);

        var plan = await service.DayPlanAsync([CreatePlace("Museum", 0)], Origin, Start,
            ScheduleTravelMode.Walk, null, Token);

        Assert.Equal(Start, Assert.Single(plan).ArrivalTime);
        Assert.Empty(_estimator.ReceivedCalls());
    }

    [Fact]
    public async Task DayPlanAsync_WhenCancelled_DoesNotRequestRoutes()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(Token);
        await source.CancelAsync();
        var service = new DayPlanningService(CreateScheduler(), _estimator);

        await Assert.ThrowsAsync<OperationCanceledException>(() => service.DayPlanAsync(
            [CreatePlace("Museum", 0.1)], Origin, Start, ScheduleTravelMode.Drive, null, source.Token));

        Assert.Empty(_estimator.ReceivedCalls());
    }
}
