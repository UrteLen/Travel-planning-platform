using NSubstitute;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class DayPlanningServiceTests
{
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
    public void DayPlan_WithoutPlaces_ReturnsEmptyPlanWithoutAskingTheScheduler()
    {
        var scheduler = CreateScheduler();

        var plan = new DayPlanningService(scheduler).DayPlan(new List<Place>(), Origin, Start, 50);

        Assert.Empty(plan);
        scheduler.DidNotReceiveWithAnyArgs()
            .TrySchedule(default, default!, out Arg.Any<DateTime>(), out Arg.Any<DateTime>());
    }

    [Fact]
    public void DayPlan_VisitsPlacesNearestFirst()
    {
        var service = new DayPlanningService(CreateScheduler());
        var places = new List<Place>
        {
            CreatePlace("Far", 0.3),
            CreatePlace("Near", 0.1),
            CreatePlace("Mid", 0.2)
        };

        var plan = service.DayPlan(places, Origin, Start, 50);

        Assert.Equal(new[] { "Near", "Mid", "Far" }, plan.Select(v => v.Place.Name));
    }

    [Fact]
    public void DayPlan_VisitsDoNotOverlapAndMoveForwardInTime()
    {
        var service = new DayPlanningService(CreateScheduler());
        var places = new List<Place> { CreatePlace("A", 0.1), CreatePlace("B", 0.2) };

        var plan = service.DayPlan(places, Origin, Start, 50);

        Assert.Equal(2, plan.Count);
        Assert.True(plan[0].ArrivalTime > Start);
        Assert.True(plan[0].DepartureTime <= plan[1].ArrivalTime);
    }

    [Fact]
    public void DayPlan_SkipsPlacesTheSchedulerRejects()
    {
        var service = new DayPlanningService(CreateScheduler(place => place.Name != "Closed"));
        var places = new List<Place> { CreatePlace("Open", 0.1), CreatePlace("Closed", 0.2) };

        var plan = service.DayPlan(places, Origin, Start, 50);

        var visit = Assert.Single(plan);
        Assert.Equal("Open", visit.Place.Name);
    }

    [Fact]
    public void DayPlan_WhenNothingCanBeScheduled_ReturnsEmptyPlan()
    {
        var service = new DayPlanningService(CreateScheduler(_ => false));

        var plan = service.DayPlan(new List<Place> { CreatePlace("A", 0.1) }, Origin, Start, 50);

        Assert.Empty(plan);
    }

    [Fact]
    public void DayPlan_UsesTheTimesReturnedByTheScheduler()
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

        var plan = new DayPlanningService(scheduler)
            .DayPlan(new List<Place> { CreatePlace("Museum", 0.1) }, Origin, Start, 50);

        var visit = Assert.Single(plan);
        Assert.Equal(openingTime, visit.ArrivalTime);
        Assert.Equal(openingTime.AddHours(2), visit.DepartureTime);
    }

    [Fact]
    public void DayPlan_DoesNotChangeTheInputList()
    {
        var service = new DayPlanningService(CreateScheduler());
        var places = new List<Place> { CreatePlace("A", 0.1), CreatePlace("B", 0.2) };

        service.DayPlan(places, Origin, Start, 50);

        Assert.Equal(2, places.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void DayPlan_WithNonPositiveSpeed_Throws(double speed)
    {
        var service = new DayPlanningService(CreateScheduler());
        var places = new List<Place> { CreatePlace("A", 0.1) };

        Assert.Throws<ArgumentOutOfRangeException>(() => service.DayPlan(places, Origin, Start, speed));
    }
}
