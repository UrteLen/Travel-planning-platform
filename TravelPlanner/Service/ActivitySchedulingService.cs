using GeoTimeZone;
using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Models;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public class ActivitySchedulingService
{
    private readonly ITravelTimeEstimator _travelTimeEstimator;

    public ActivitySchedulingService(ITravelTimeEstimator travelTimeEstimator)
    {
        _travelTimeEstimator = travelTimeEstimator;
    }

    public bool HasTimeConflict(ScheduledActivity first, ScheduledActivity second)
    {
        return first.StartTime < second.EndTime && second.StartTime < first.EndTime;
    }

    public bool HasTravelTimeConflict(
        ScheduledActivity first,
        ScheduledActivity second,
        TimeSpan travelTime)
    {
        var earlier = first.StartTime <= second.StartTime ? first : second;
        var later = first.StartTime <= second.StartTime ? second : first;

        return earlier.EndTime + travelTime > later.StartTime;
    }

    public bool HasOpeningHoursConflict(ScheduledActivity scheduled)
    {
        if (scheduled.Activity.WeeklyHours is { } hours)
        {
            return !hours.CanVisit(scheduled.StartTime, scheduled.Activity.Duration);
        }

        var openingTime = scheduled.Activity.OpeningTime;
        var closingTime = scheduled.Activity.ClosingTime;

        if (openingTime == null || closingTime == null)
        {
            return false;
        }

        DateTime openingDateTime;
        DateTime closingDateTime;

        if (closingTime.Value > openingTime.Value)
        {
            // Opens and closes on the same day
            openingDateTime = scheduled.StartTime.Date + openingTime.Value;
            closingDateTime = scheduled.StartTime.Date + closingTime.Value;
        }
        else
        {
            // Closing time is after midnight
            if (scheduled.StartTime.TimeOfDay >= openingTime.Value)
            {
                openingDateTime = scheduled.StartTime.Date + openingTime.Value;
                closingDateTime = scheduled.StartTime.Date.AddDays(1) + closingTime.Value;
            }
            else
            {
                openingDateTime = scheduled.StartTime.Date.AddDays(-1) + openingTime.Value;
                closingDateTime = scheduled.StartTime.Date + closingTime.Value;
            }
        }

        return scheduled.StartTime < openingDateTime ||
               scheduled.EndTime > closingDateTime;
    }

    public List<ScheduledActivity> GetDailySchedule(
        IEnumerable<ScheduledActivity> activities,
        DateTime date)
    {
        var dayStart = date.Date;
        var dayEnd = dayStart.AddDays(1);

        return activities
            .Where(activity =>
                activity.StartTime < dayEnd &&
                activity.EndTime > dayStart)
            .OrderBy(activity => activity.StartTime)
            .ToList();
    }

    private async Task ValidateScheduleAsync(
        Trip trip,
        ScheduledActivity scheduledActivity,
        ScheduleTravelMode travelMode,
        ScheduledActivity? ignoredActivity = null)
    {
        var otherActivities = trip.ScheduledActivities
            .Where(activity => activity != ignoredActivity)
            .ToList();

        ValidateActivityTiming(trip, scheduledActivity, travelMode, otherActivities);

        foreach (var (from, to) in GetTravelLegs(otherActivities, scheduledActivity))
        {
            var duration = await EstimateTravelAsync(trip, from, to);
            if (HasTravelTimeConflict(from, to, duration))
            {
                throw new InvalidOperationException("Activity cannot be scheduled due to a travel time conflict with another activity.");
            }
        }
    }

    private void ValidateActivityTiming(
        Trip trip,
        ScheduledActivity scheduledActivity,
        ScheduleTravelMode travelMode,
        IEnumerable<ScheduledActivity> otherActivities)
    {
        if (!Enum.IsDefined(travelMode))
        {
            throw new ArgumentException(
                "Choose a supported travel mode.",
                nameof(travelMode));
        }

        if (scheduledActivity.StartTime.Date < trip.StartDate.Date)
        {
            throw new InvalidOperationException("Activity cannot be scheduled before the trip starts.");
        }

        if (scheduledActivity.EndTime > trip.EndDate.Date.AddDays(1))
        {
            throw new InvalidOperationException("Activity cannot be scheduled after the trip ends.");
        }

        if (HasOpeningHoursConflict(scheduledActivity))
        {
            throw new InvalidOperationException("Activity cannot be scheduled outside of its opening hours.");
        }

        foreach (ScheduledActivity existingActivity in otherActivities)
        {
            if (HasTimeConflict(scheduledActivity, existingActivity))
            {
                throw new InvalidOperationException("Activity cannot be scheduled due to a time conflict with another activity.");
            }
        }
    }

    public async Task<TravelTimePreviewResponse> PreviewTravelTimeAsync(
        Trip trip,
        TripActivity activity,
        DateTime startTime,
        ScheduleTravelMode travelMode,
        Guid? scheduledActivityId,
        CancellationToken cancellationToken = default)
    {
        var candidate = new ScheduledActivity(activity, startTime) { TravelMode = travelMode };
        var others = trip.ScheduledActivities.Where(entry => entry.Id != scheduledActivityId).ToList();
        ValidateActivityTiming(trip, candidate, travelMode, others);
        var legs = new List<TravelTimeLegResponse>();

        foreach (var (from, to) in GetTravelLegs(others, candidate))
        {
            var duration = await EstimateTravelAsync(trip, from, to, cancellationToken);
            legs.Add(new TravelTimeLegResponse(from.Activity.Name, to.Activity.Name, duration.TotalMinutes));
        }

        return new TravelTimePreviewResponse(legs);
    }

    private static IEnumerable<(ScheduledActivity From, ScheduledActivity To)> GetTravelLegs(
        IEnumerable<ScheduledActivity> activities,
        ScheduledActivity candidate)
    {
        var entries = activities.ToList();
        var previous = entries.Where(entry => entry.StartTime < candidate.StartTime)
            .MaxBy(entry => entry.StartTime);
        var next = entries.Where(entry => entry.StartTime > candidate.StartTime)
            .MinBy(entry => entry.StartTime);

        if (previous is not null)
        {
            yield return (previous, candidate);
        }

        if (next is not null)
        {
            yield return (candidate, next);
        }
    }

    private Task<TimeSpan> EstimateTravelAsync(
        Trip trip,
        ScheduledActivity from,
        ScheduledActivity to,
        CancellationToken cancellationToken = default)
    {
        if (from.Activity.Location.Equals(to.Activity.Location))
        {
            return Task.FromResult(TimeSpan.Zero);
        }

        TimeZoneInfo? timeZone = null;
        if (to.TravelMode == ScheduleTravelMode.Transit)
        {
            var origin = from.Activity.Location;
            var latitude = trip.DestinationLatitude ?? origin.Latitude;
            var longitude = trip.DestinationLongitude ?? origin.Longitude;
            var zoneId = TimeZoneLookup.GetTimeZone(latitude, longitude).Result;
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(zoneId);
        }

        return _travelTimeEstimator.EstimateAsync(
            from.Activity.Location, to.Activity.Location, to.TravelMode, from.EndTime, timeZone, cancellationToken);
    }

    public async Task<ScheduledActivity> ScheduleActivityAsync(
        Trip trip,
        TripActivity activity,
        DateTime startTime,
        ScheduleTravelMode travelMode)
    {
        var scheduledActivity = new ScheduledActivity(activity, startTime) { TravelMode = travelMode };

        await ValidateScheduleAsync(trip, scheduledActivity, travelMode);

        trip.ScheduledActivities.Add(scheduledActivity);

        return scheduledActivity;
    }

    public bool RemoveScheduledActivity(Trip trip, Guid scheduledActivityId)
    {
        var scheduledActivity = trip.ScheduledActivities.FindById(scheduledActivityId);

        if (scheduledActivity == null)
        {
            return false;
        }

        return trip.ScheduledActivities.Remove(scheduledActivity);
    }

    public async Task<ScheduledActivity> UpdateScheduledActivityAsync(
        Trip trip,
        Guid scheduledActivityId,
        DateTime newStartTime,
        ScheduleTravelMode travelMode)
    {
        var scheduledActivity = trip.ScheduledActivities.FindById(scheduledActivityId);

        if (scheduledActivity == null)
        {
            throw new KeyNotFoundException("Scheduled activity not found.");
        }

        var candidate = new ScheduledActivity(scheduledActivity.Activity, newStartTime) { TravelMode = travelMode };
        await ValidateScheduleAsync(trip, candidate, travelMode, scheduledActivity);
        scheduledActivity.StartTime = newStartTime;
        scheduledActivity.TravelMode = travelMode;

        return scheduledActivity;
    }
}
