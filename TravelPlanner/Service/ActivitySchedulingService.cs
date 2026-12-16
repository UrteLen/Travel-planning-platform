using TravelPlanner.Extensions;
using TravelPlanner.Models;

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
        double speedKmh,
        ScheduledActivity? ignoredActivity = null)
    {
        var otherActivities = trip.ScheduledActivities
            .Where(activity => activity != ignoredActivity)
            .ToList();

        if (speedKmh <= 0 || !double.IsFinite(speedKmh))
        {
            throw new ArgumentException(
                "Speed must be a positive, finite number.",
                nameof(speedKmh));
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

        var previousActivity = otherActivities
            .Where(activity => activity.StartTime < scheduledActivity.StartTime)
            .OrderByDescending(activity => activity.StartTime)
            .FirstOrDefault();

        var nextActivity = otherActivities
            .Where(activity => activity.StartTime > scheduledActivity.StartTime)
            .OrderBy(activity => activity.StartTime)
            .FirstOrDefault();

        if (previousActivity != null)
        {
            var travelTime = await _travelTimeEstimator.EstimateAsync(
                previousActivity.Activity.Location,
                scheduledActivity.Activity.Location,
                speedKmh);

            if (HasTravelTimeConflict(scheduledActivity, previousActivity, travelTime))
            {
                throw new InvalidOperationException("Activity cannot be scheduled due to a travel time conflict with another activity.");
            }
        }

        if (nextActivity != null)
        {
            var travelTime = await _travelTimeEstimator.EstimateAsync(
                scheduledActivity.Activity.Location,
                nextActivity.Activity.Location,
                speedKmh);

            if (HasTravelTimeConflict(scheduledActivity, nextActivity, travelTime))
            {
                throw new InvalidOperationException("Activity cannot be scheduled due to a travel time conflict with another activity.");
            }
        }
    }

    public async Task<ScheduledActivity> ScheduleActivityAsync(
        Trip trip,
        TripActivity activity,
        DateTime startTime,
        double speedKmh)
    {
        var scheduledActivity = new ScheduledActivity(activity, startTime);

        await ValidateScheduleAsync(trip, scheduledActivity, speedKmh);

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
        double speedKmh)
    {
        var scheduledActivity = trip.ScheduledActivities.FindById(scheduledActivityId);

        if (scheduledActivity == null)
        {
            throw new KeyNotFoundException("Scheduled activity not found.");
        }

        var candidate = new ScheduledActivity(scheduledActivity.Activity, newStartTime);
        await ValidateScheduleAsync(trip, candidate, speedKmh, scheduledActivity);
        scheduledActivity.StartTime = newStartTime;

        return scheduledActivity;
    }
}
