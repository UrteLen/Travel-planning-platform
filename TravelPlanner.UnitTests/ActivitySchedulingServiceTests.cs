using NSubstitute;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ActivitySchedulingServiceTests
{
    [Fact]
    public async Task ScheduleActivity_WhenActivitiesOverlap_RejectsNewActivity()
    {
        var trip = new Trip
        {
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 1)
        };

        var firstActivity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);

        var overlappingActivity = new TripActivity(
            "City tour",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);

        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        await service.ScheduleActivityAsync(
            trip,
            firstActivity,
            new DateTime(2026, 12, 1, 10, 0, 0),
            ScheduleTravelMode.Drive);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ScheduleActivityAsync(
                trip,
                overlappingActivity,
                new DateTime(2026, 12, 1, 10, 30, 0),
                ScheduleTravelMode.Drive));

        Assert.Contains("time conflict", exception.Message);

        var scheduledActivity = Assert.Single(trip.ScheduledActivities);
        Assert.Equal(firstActivity.Id, scheduledActivity.Activity.Id);
    }

    [Fact]
    public async Task ScheduleActivity_WhenActivitiesTouchButDoNotOverlap_AllowsBoth()
    {
        var trip = new Trip
        {
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 1)
        };

        var firstActivity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);

        var secondActivity = new TripActivity(
            "City tour",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);

        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        await service.ScheduleActivityAsync(
            trip,
            firstActivity,
            new DateTime(2026, 12, 1, 10, 0, 0),
            ScheduleTravelMode.Drive);

        var secondScheduledActivity = await service.ScheduleActivityAsync(
            trip,
            secondActivity,
            new DateTime(2026, 12, 1, 11, 0, 0),
            ScheduleTravelMode.Drive);

        Assert.Equal(2, trip.ScheduledActivities.Count);
        Assert.Contains(secondScheduledActivity, trip.ScheduledActivities);
    }

    [Fact]
    public async Task ScheduleActivity_WhenTravelTimeDoesNotFit_RejectsNewActivity()
    {
        var trip = new Trip
        {
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 1)
        };

        var firstActivity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);

        var secondActivity = new TripActivity(
            "City tour",
            Category.Activities,
            new GeoLocation(54.6872, 25.2897),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);

        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        await service.ScheduleActivityAsync(
            trip,
            firstActivity,
            new DateTime(2026, 12, 1, 10, 0, 0),
            ScheduleTravelMode.Drive);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ScheduleActivityAsync(
                trip,
                secondActivity,
                new DateTime(2026, 12, 1, 11, 0, 0),
                ScheduleTravelMode.Drive));

        Assert.Contains("travel time conflict", exception.Message);

        var scheduledActivity = Assert.Single(trip.ScheduledActivities);
        Assert.Equal(firstActivity.Id, scheduledActivity.Activity.Id);
    }

    [Fact]
    public async Task ScheduleActivity_WhenActivityEndsAfterClosing_RejectsNewActivity()
    {
        var trip = new Trip
        {
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 1)
        };

        var activity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m,
            openingTime: TimeSpan.FromHours(9),
            closingTime: TimeSpan.FromHours(17));

        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ScheduleActivityAsync(
                trip,
                activity,
                new DateTime(2026, 12, 1, 16, 30, 0),
                ScheduleTravelMode.Drive));

        Assert.Contains("opening hours", exception.Message);

        Assert.Empty(trip.ScheduledActivities);
    }

    [Fact]
    public async Task ScheduleActivity_WhenActivityEndsAtClosing_AllowsActivity()
    {
        var trip = new Trip
        {
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 1)
        };

        var activity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m,
            openingTime: TimeSpan.FromHours(9),
            closingTime: TimeSpan.FromHours(17));

        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        var scheduledActivity = await service.ScheduleActivityAsync(
            trip,
            activity,
            new DateTime(2026, 12, 1, 16, 0, 0),
            ScheduleTravelMode.Drive);

        var savedActivity = Assert.Single(trip.ScheduledActivities);
        Assert.Same(scheduledActivity, savedActivity);
        Assert.Equal(activity.Id, savedActivity.Activity.Id);
    }

    [Fact]
    public void GetDailySchedule_WhenActivitySpansMidnight_IncludesItOnBothDays()
    {
        var activity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(2),
            estimatedCost: 12m);

        var scheduledActivity = new ScheduledActivity(
            activity,
            new DateTime(2026, 12, 1, 23, 0, 0));

        var scheduledActivities = new[] { scheduledActivity };
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        var firstDaySchedule = service.GetDailySchedule(
            scheduledActivities,
            new DateTime(2026, 12, 1));

        var secondDaySchedule = service.GetDailySchedule(
            scheduledActivities,
            new DateTime(2026, 12, 2));

        Assert.Same(scheduledActivity, Assert.Single(firstDaySchedule));
        Assert.Same(scheduledActivity, Assert.Single(secondDaySchedule));
    }

    [Fact]
    public async Task ScheduleActivity_WhenTravelModeIsInvalid_DoesNotAddActivity()
    {
        var trip = CreateTrip();
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        await Assert.ThrowsAsync<ArgumentException>(() => service.ScheduleActivityAsync(
            trip, CreateActivity(), trip.StartDate.AddHours(10), (ScheduleTravelMode)999));

        Assert.Empty(trip.ScheduledActivities);
    }

    [Fact]
    public async Task UpdateScheduledActivity_WhenTravelModeIsInvalid_KeepsOriginalTimeAndMode()
    {
        var trip = CreateTrip();
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());
        var start = trip.StartDate.AddHours(10);
        var entry = await service.ScheduleActivityAsync(trip, CreateActivity(), start, ScheduleTravelMode.Walk);

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateScheduledActivityAsync(
            trip, entry.Id, start.AddHours(1), (ScheduleTravelMode)999));

        Assert.Equal(start, entry.StartTime);
        Assert.Equal(ScheduleTravelMode.Walk, entry.TravelMode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(24)]
    public async Task ScheduleActivity_WhenOutsideTrip_DoesNotAddActivity(int startHour)
    {
        var trip = CreateTrip();
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ScheduleActivityAsync(
            trip, CreateActivity(), trip.StartDate.AddHours(startHour), ScheduleTravelMode.Drive));

        Assert.Empty(trip.ScheduledActivities);
    }

    [Fact]
    public async Task UpdateScheduledActivity_WhenNewTimeConflicts_PreservesOriginalSchedule()
    {
        var trip = CreateTrip();
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());
        var first = await service.ScheduleActivityAsync(trip, CreateActivity(), trip.StartDate.AddHours(10), ScheduleTravelMode.Drive);
        var second = await service.ScheduleActivityAsync(trip, CreateActivity(), trip.StartDate.AddHours(12), ScheduleTravelMode.Drive);
        var originalStart = second.StartTime;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateScheduledActivityAsync(
            trip, second.Id, first.StartTime.AddMinutes(30), ScheduleTravelMode.Drive));

        Assert.Equal(originalStart, second.StartTime);
        Assert.Equal(2, trip.ScheduledActivities.Count);
        Assert.Contains(first, trip.ScheduledActivities);
        Assert.Contains(second, trip.ScheduledActivities);
    }

    [Fact]
    public async Task UpdateScheduledActivity_WhenTimeIsValid_UpdatesExistingEntry()
    {
        var trip = CreateTrip();
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());
        var scheduled = await service.ScheduleActivityAsync(trip, CreateActivity(), trip.StartDate.AddHours(10), ScheduleTravelMode.Drive);
        var newStart = trip.StartDate.AddHours(11);

        var updated = await service.UpdateScheduledActivityAsync(trip, scheduled.Id, newStart, ScheduleTravelMode.Drive);

        Assert.Same(scheduled, updated);
        Assert.Same(updated, Assert.Single(trip.ScheduledActivities));
        Assert.Equal(newStart, updated.StartTime);
        Assert.Equal(newStart.AddHours(1), updated.EndTime);
    }

    [Fact]
    public async Task RemoveScheduledActivity_WhenEntryExists_RemovesItAndReportsMissingEntry()
    {
        var trip = CreateTrip();
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());
        var scheduled = await service.ScheduleActivityAsync(trip, CreateActivity(), trip.StartDate.AddHours(10), ScheduleTravelMode.Drive);

        Assert.True(service.RemoveScheduledActivity(trip, scheduled.Id));
        Assert.False(service.RemoveScheduledActivity(trip, scheduled.Id));
        Assert.Empty(trip.ScheduledActivities);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => service.UpdateScheduledActivityAsync(
            trip, scheduled.Id, trip.StartDate.AddHours(11), ScheduleTravelMode.Drive));
    }

    [Theory]
    [InlineData(23, false)]
    [InlineData(1, false)]
    [InlineData(12, true)]
    public void HasOpeningHoursConflict_WhenOpenOvernight_UsesCorrectOpeningDay(
        int startHour,
        bool expectedConflict)
    {
        var activity = new TripActivity(
            "Night tour",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            openingTime: TimeSpan.FromHours(22),
            closingTime: TimeSpan.FromHours(2));
        var scheduled = new ScheduledActivity(activity, new DateTime(2026, 12, 1).AddHours(startHour));
        var service = new ActivitySchedulingService(new StraightLineTravelTimeEstimator());

        Assert.Equal(expectedConflict, service.HasOpeningHoursConflict(scheduled));
    }

    [Fact]
    public async Task ScheduleActivityAsync_WhenEstimatedTravelTimeExceedsGap_LeavesScheduleUnchanged()
    {
        var trip = CreateTrip();
        var departureActivity = CreateActivity();
        var destinationActivity = new TripActivity(
            "Gallery",
            Category.Activities,
            new GeoLocation(54.7000, 25.3000),
            TimeSpan.FromHours(1));
        var existing = new ScheduledActivity(departureActivity, trip.StartDate.AddHours(10));
        trip.ScheduledActivities.Add(existing);
        var estimator = Substitute.For<ITravelTimeEstimator>();
        estimator.EstimateAsync(departureActivity.Location, destinationActivity.Location, ScheduleTravelMode.Drive,
                existing.EndTime, cancellationToken: Arg.Any<CancellationToken>())
            .Returns(TimeSpan.FromMinutes(25));
        var service = new ActivitySchedulingService(estimator);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ScheduleActivityAsync(trip, destinationActivity, existing.EndTime.AddMinutes(15), ScheduleTravelMode.Drive));

        Assert.Contains("travel time conflict", exception.Message);
        Assert.Same(existing, Assert.Single(trip.ScheduledActivities));
    }

    private static Trip CreateTrip()
    {
        return new Trip
        {
            StartDate = new DateTime(2026, 12, 1),
            EndDate = new DateTime(2026, 12, 1)
        };
    }

    private static TripActivity CreateActivity()
    {
        return new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1),
            estimatedCost: 12m);
    }
}
