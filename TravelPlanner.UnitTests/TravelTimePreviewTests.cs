using NSubstitute;
using TravelPlanner.Enums;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class TravelTimePreviewTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PreviewTravelTimeAsync_WhenActivitiesHaveDifferentModes_UsesTheModeOfEachDestination()
    {
        var first = CreateActivity("Museum", 54.6);
        var middle = CreateActivity("Cafe", 54.7);
        var last = CreateActivity("Park", 54.8);
        var day = new DateTime(2026, 12, 1);
        var trip = new Trip
        {
            StartDate = day,
            EndDate = day,
            ScheduledActivities = new List<ScheduledActivity>
            {
                new(first, day.AddHours(9)),
                new(last, day.AddHours(14)) { TravelMode = ScheduleTravelMode.Drive }
            }
        };
        var cancellationToken = TestContext.Current.CancellationToken;
        var estimator = Substitute.For<ITravelTimeEstimator>();
        estimator.EstimateAsync(first.Location, middle.Location, ScheduleTravelMode.Walk, day.AddHours(10), null, cancellationToken)
            .Returns(TimeSpan.FromMinutes(15));
        estimator.EstimateAsync(middle.Location, last.Location, ScheduleTravelMode.Drive, day.AddHours(12), null, cancellationToken)
            .Returns(TimeSpan.FromMinutes(25));
        var service = new ActivitySchedulingService(estimator);

        var result = await service.PreviewTravelTimeAsync(trip, middle, day.AddHours(11), ScheduleTravelMode.Walk, null, cancellationToken);

        Assert.Equal(2, result.Legs.Count);
        Assert.Equal(("Museum", "Cafe", 15d), (result.Legs[0].From, result.Legs[0].To, result.Legs[0].DurationMinutes));
        Assert.Equal(("Cafe", "Park", 25d), (result.Legs[1].From, result.Legs[1].To, result.Legs[1].DurationMinutes));
        Assert.Equal(2, trip.ScheduledActivities.Count);
    }

    [Fact]
    public async Task PreviewTravelTimeAsync_WhenRoutesIsUnavailable_ReportsUnavailable()
    {
        var first = CreateActivity("Museum", 54.6);
        var second = CreateActivity("Cafe", 54.7);
        var day = new DateTime(2026, 12, 1);
        var trip = new Trip { StartDate = day, EndDate = day, ScheduledActivities = new List<ScheduledActivity> { new(first, day.AddHours(9)) } };
        var service = new ActivitySchedulingService(new UnavailableTravelTimeEstimator());

        await Assert.ThrowsAsync<TravelTimeUnavailableException>(() =>
            service.PreviewTravelTimeAsync(trip, second, day.AddHours(11), ScheduleTravelMode.Drive, null, Token));
    }

    [Theory]
    [InlineData(51.5074, -0.1278, "Europe/London")]
    [InlineData(35.6762, 139.6503, "Asia/Tokyo")]
    [InlineData(null, null, "Europe/Vilnius")]
    public async Task PreviewTravelTimeAsync_WhenUsingTransit_UsesTripLocationOrOrigin(
        double? latitude,
        double? longitude,
        string expectedZone)
    {
        var first = CreateActivity("Museum", 54.6872);
        var second = CreateActivity("Cafe", 54.7);
        var day = new DateTime(2026, 12, 17);
        var entry = new ScheduledActivity(first, day.AddHours(9));
        var trip = new Trip
        {
            StartDate = day,
            EndDate = day,
            DestinationLatitude = latitude,
            DestinationLongitude = longitude,
            ScheduledActivities = new List<ScheduledActivity> { entry }
        };
        var estimator = Substitute.For<ITravelTimeEstimator>();
        var service = new ActivitySchedulingService(estimator);

        await service.PreviewTravelTimeAsync(trip, second, day.AddHours(11), ScheduleTravelMode.Transit, null, Token);

        await estimator.Received(1).EstimateAsync(
            first.Location,
            second.Location,
            ScheduleTravelMode.Transit,
            entry.EndTime,
            Arg.Is<TimeZoneInfo?>(zone => zone != null && zone.Id == expectedZone),
            Token);
    }

    [Fact]
    public async Task PreviewTravelTimeAsync_WhenActivitiesOverlap_DoesNotRequestRoutes()
    {
        var day = new DateTime(2026, 12, 17);
        var first = CreateActivity("Museum", 54.6);
        var second = CreateActivity("Cafe", 54.7);
        var trip = new Trip
        {
            StartDate = day,
            EndDate = day,
            ScheduledActivities = new List<ScheduledActivity> { new(first, day.AddHours(9)) }
        };
        var estimator = Substitute.For<ITravelTimeEstimator>();
        var service = new ActivitySchedulingService(estimator);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.PreviewTravelTimeAsync(
                trip, second, day.AddHours(9.5), ScheduleTravelMode.Drive, null, Token));

        Assert.Empty(estimator.ReceivedCalls());
    }

    private static TripActivity CreateActivity(string name, double latitude) =>
        new(name, Category.Activities, new GeoLocation(latitude, 25.2), TimeSpan.FromHours(1));
}
