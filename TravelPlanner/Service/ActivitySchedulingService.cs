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
        ScheduledActivity? ignoredActivity = null)
    {
        var otherActivities = trip.ScheduledActivities
            .Where(activity => activity != ignoredActivity)
            .ToList();

        ValidateActivityTiming(trip, scheduledActivity, otherActivities);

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
        IEnumerable<ScheduledActivity> otherActivities)
    {
        if (!Enum.IsDefined(scheduledActivity.TravelMode))
        {
            throw new ArgumentException(
                "Choose a supported travel mode.",
                nameof(scheduledActivity.TravelMode));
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
        var otherActivities = trip.ScheduledActivities
            .Where(scheduled => scheduled.Id != scheduledActivityId)
            .ToList();

        ValidateActivityTiming(trip, candidate, otherActivities);

        var legs = new List<TravelTimeLegResponse>();

        foreach (var (from, to) in GetTravelLegs(otherActivities, candidate))
        {
            var duration = await EstimateTravelAsync(trip, from, to, cancellationToken);
            legs.Add(new TravelTimeLegResponse(from.Activity.Name, to.Activity.Name, duration.TotalMinutes));
        }

        return new TravelTimePreviewResponse(legs);
    }

    private static IEnumerable<(ScheduledActivity From, ScheduledActivity To)> GetTravelLegs(
        IReadOnlyCollection<ScheduledActivity> activities,
        ScheduledActivity candidate)
    {
        var previous = activities
            .Where(activity => activity.StartTime < candidate.StartTime)
            .MaxBy(activity => activity.StartTime);

        var next = activities
            .Where(activity => activity.StartTime > candidate.StartTime)
            .MinBy(activity => activity.StartTime);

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

        var timeZone = trip.GetTravelTimeZone(to.TravelMode, from.Activity.Location);
        return _travelTimeEstimator.EstimateAsync(
            from.Activity.Location, to.Activity.Location, to.TravelMode, from.EndTime, timeZone, cancellationToken);
    }

    public async Task<List<ScheduledActivity>> PrepareRouteAsync(
        Trip trip, IEnumerable<PlannedVisit> visits, CancellationToken cancellationToken)
    {
        var schedule = new List<ScheduledActivity>(trip.ScheduledActivities);
        var additions = new List<ScheduledActivity>();
        foreach (var visit in visits)
        {
            var place = visit.Place;
            var activity = trip.Activities.SingleOrDefault(a => a.Id == place.SourceActivityId);
            if (activity is null || visit.TravelMode is not { } mode
                || activity.Name != place.Name || !activity.Location.Equals(place.Location)
                || activity.Duration != place.VisitDuration
                || (activity.OpeningTime ?? TimeSpan.Zero) != place.OpeningTime
                || (activity.ClosingTime ?? TimeSpan.Zero) != place.ClosingTime)
            {
                throw new InvalidOperationException($"Generate a new route before scheduling “{place.Name}”.");
            }

            if (schedule.Any(e => e.SourceVisitId == visit.Id
                || (e.Activity.Id == activity.Id && e.StartTime == visit.ArrivalTime)))
            {
                continue;
            }

            var entry = new ScheduledActivity(activity, visit.ArrivalTime)
            {
                SourceVisitId = visit.Id,
                TravelMode = mode
            };
            try
            {
                ValidateActivityTiming(trip, entry, schedule);
            }
            catch (InvalidOperationException ex)
            {
                throw new InvalidOperationException($"“{activity.Name}” at {entry.StartTime:dd MMM HH:mm}: {ex.Message}", ex);
            }
            additions.Add(entry);
            schedule.Add(entry);
        }

        // Check only the new connections in the final timetable, once per leg.
        var ordered = schedule.OrderBy(e => e.StartTime).ToList();
        var added = additions.ToHashSet();
        foreach (var (from, to) in ordered.Zip(ordered.Skip(1)))
        {
            if (!added.Contains(from) && !added.Contains(to)) continue;
            var travel = await EstimateTravelAsync(trip, from, to, cancellationToken);
            if (HasTravelTimeConflict(from, to, travel))
            {
                throw new InvalidOperationException(
                    $"Not enough travel time between “{from.Activity.Name}” and “{to.Activity.Name}”.");
            }
        }

        return additions;
    }

    public async Task<ScheduledActivity> ScheduleActivityAsync(
        Trip trip,
        TripActivity activity,
        DateTime startTime,
        ScheduleTravelMode travelMode)
    {
        var scheduledActivity = new ScheduledActivity(activity, startTime) { TravelMode = travelMode };

        await ValidateScheduleAsync(trip, scheduledActivity);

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
        await ValidateScheduleAsync(trip, candidate, scheduledActivity);
        scheduledActivity.StartTime = newStartTime;
        scheduledActivity.TravelMode = travelMode;

        return scheduledActivity;
    }
}
