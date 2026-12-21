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
    public async Task SameNames_UsesIdsAndSkipsOnlyMatchingStartTimes()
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

    [Theory]
    [InlineData("deleted")]
    [InlineData("changed")]
    [InlineData("legacy")]
    [InlineData("closed")]
    public async Task InvalidVisit_RejectsRoute(string reason)
    {
        var activity = new TripActivity("Museum", Category.Activities, new GeoLocation(0, 0), TimeSpan.FromHours(1));
        var trip = new Trip { StartDate = Day, EndDate = Day, Activities = [activity] };
        var visit = Visit(activity, 9);
        if (reason == "deleted") trip.Activities.Clear();
        if (reason == "changed") activity.Duration = TimeSpan.FromHours(2);
        if (reason == "legacy") visit = visit with { TravelMode = null };
        if (reason == "closed") activity.WeeklyHours = new WeeklyHours([]);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.PrepareRouteAsync(trip, [visit], TestContext.Current.CancellationToken));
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
