using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ApplyRouteTests
{
    private readonly ActivitySchedulingService _service = new(new StraightLineTravelTimeEstimator());
    private static readonly DateTime Day = new(2027, 5, 12);

    private static PlannedVisit Visit(TripActivity activity, int hour) =>
        new(new Place
        {
            SourceActivityId = activity.Id,
            Name = activity.Name,
            Location = activity.Location,
            VisitDuration = activity.Duration
        }, Day.AddHours(hour), Day.AddHours(hour) + activity.Duration) { TravelMode = ScheduleTravelMode.Walk };

    [Fact]
    public async Task ManualEntries_MatchByActivityIdAndStartTime()
    {
        var first = new TripActivity("Museum", Category.Activities, new GeoLocation(0, 0), TimeSpan.FromHours(1));
        var second = new TripActivity(first.Name, first.Category, first.Location, first.Duration);
        var trip = new Trip { StartDate = Day, EndDate = Day, Activities = [first, second],
            ScheduledActivities = [new ScheduledActivity(first, Day.AddHours(9))] };

        var additions = await _service.PrepareRouteAsync(trip,
            [Visit(first, 9), Visit(second, 10), Visit(first, 11)], TestContext.Current.CancellationToken);

        Assert.Equal([second.Id, first.Id], additions.Select(e => e.Activity.Id));
        Assert.Single(trip.ScheduledActivities);
    }

    private static (Trip Trip, TripActivity Activity, PlannedVisit Visit) MuseumVisit()
    {
        var activity = new TripActivity("Museum", Category.Activities, new GeoLocation(0, 0), TimeSpan.FromHours(1));
        var trip = new Trip { StartDate = Day, EndDate = Day, Activities = [activity] };
        return (trip, activity, Visit(activity, 9));
    }

    [Fact]
    public async Task RegeneratedRoute_SkipsPreviouslyAppliedActivityAtAnotherTime()
    {
        var (trip, activity, original) = MuseumVisit();
        trip.ScheduledActivities.Add(new ScheduledActivity(activity, Day.AddHours(12))
        {
            SourceVisitId = original.Id
        });

        var additions = await _service.PrepareRouteAsync(trip, [Visit(activity, 15)], TestContext.Current.CancellationToken);

        Assert.Empty(additions);
        Assert.Equal(Day.AddHours(12), Assert.Single(trip.ScheduledActivities).StartTime);
    }

    [Fact]
    public async Task DeletedActivity_RejectsRoute()
    {
        var (trip, _, visit) = MuseumVisit();
        trip.Activities.Clear();
        await AssertRejectedAsync(trip, visit, "Generate a new route");
    }

    [Fact]
    public async Task ChangedDuration_RejectsRoute()
    {
        var (trip, activity, visit) = MuseumVisit();
        activity.Duration = TimeSpan.FromHours(2);
        await AssertRejectedAsync(trip, visit, "Generate a new route");
    }

    [Fact]
    public async Task MissingTravelMode_RejectsLegacyRoute()
    {
        var (trip, _, visit) = MuseumVisit();
        await AssertRejectedAsync(trip, visit with { TravelMode = null }, "Generate a new route");
    }

    [Fact]
    public async Task ClosedMuseum_RejectsRoute()
    {
        var (trip, activity, visit) = MuseumVisit();
        activity.WeeklyHours = new WeeklyHours([]);
        await AssertRejectedAsync(trip, visit, "outside of its opening hours");
    }

    private async Task AssertRejectedAsync(Trip trip, PlannedVisit visit, string expectedMessage)
    {
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.PrepareRouteAsync(trip, [visit], TestContext.Current.CancellationToken));
        Assert.Contains(expectedMessage, error.Message);
        Assert.Contains("Museum", error.Message);
        Assert.Empty(trip.ScheduledActivities);
    }

    [Fact]
    public async Task ExistingNextActivity_RequiresTimeToGetThere()
    {
        var museum = new TripActivity("Museum", Category.Activities, new GeoLocation(0, 0), TimeSpan.FromHours(1));
        var park = new TripActivity("Park", Category.Activities, new GeoLocation(0, 1), TimeSpan.FromHours(1));
        var trip = new Trip { StartDate = Day, EndDate = Day, Activities = [museum, park],
            ScheduledActivities = [new ScheduledActivity(park, Day.AddHours(10))] };

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.PrepareRouteAsync(trip, [Visit(museum, 9)], TestContext.Current.CancellationToken));

        Assert.Contains("travel time", error.Message);
        Assert.Single(trip.ScheduledActivities);
    }
}
