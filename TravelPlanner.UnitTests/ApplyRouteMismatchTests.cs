using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ApplyRouteMismatchTests
{
    private readonly ActivitySchedulingService _service = new(new StraightLineTravelTimeEstimator());
    private static readonly DateTime Day = new(2027, 5, 12);

    private static (Trip Trip, TripActivity Activity, PlannedVisit Visit) MuseumVisit()
    {
        var activity = new TripActivity("Museum", Category.Activities, new GeoLocation(0, 0), TimeSpan.FromHours(1));
        var visit = new PlannedVisit(
            new Place
            {
                SourceActivityId = activity.Id,
                Name = activity.Name,
                Location = activity.Location,
                VisitDuration = activity.Duration
            },
            Day.AddHours(9),
            Day.AddHours(9) + activity.Duration)
        { TravelMode = ScheduleTravelMode.Walk };
        var trip = new Trip { StartDate = Day, EndDate = Day, Activities = [activity] };
        return (trip, activity, visit);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("location")]
    [InlineData("opening")]
    [InlineData("closing")]
    public async Task ChangedActivity_RejectsTheGeneratedRoute(string change)
    {
        var (trip, activity, visit) = MuseumVisit();
        switch (change)
        {
            case "name": activity.Name = "Renamed"; break;
            case "location": activity.Location = new GeoLocation(1, 1); break;
            case "opening": activity.OpeningTime = TimeSpan.FromHours(8); break;
            case "closing": activity.ClosingTime = TimeSpan.FromHours(20); break;
        }

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.PrepareRouteAsync(trip, [visit], TestContext.Current.CancellationToken));

        Assert.Contains("Generate a new route", error.Message);
    }
}