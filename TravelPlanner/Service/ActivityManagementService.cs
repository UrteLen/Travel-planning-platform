using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Extensions;

namespace TravelPlanner.Service;

public class ActivityManagementService : IActivityScheduleService, ITripActivityService, IActivityVotingService
{
    private const string ScheduleChangedMessage = "The schedule changed while checking travel time. Please try again.";

    private readonly TravelPlannerDbContext _db;
    private readonly ActivityService _activityService;
    private readonly ActivityImportService _activityImportService;
    private readonly ActivityVotingService _activityVotingService;
    private readonly ActivitySchedulingService _activitySchedulingService;

    public ActivityManagementService(
        TravelPlannerDbContext db,
        ActivityService activityService,
        ActivityImportService activityImportService,
        ActivityVotingService activityVotingService,
        ActivitySchedulingService activitySchedulingService)
    {
        _db = db;
        _activityService = activityService;
        _activityImportService = activityImportService;
        _activityVotingService = activityVotingService;
        _activitySchedulingService = activitySchedulingService;
    }

    public async Task<TripActivity?> AddActivityAsync(
        Guid tripId,
        string name,
        string category,
        double latitude,
        double longitude,
        double durationHours,
        decimal estimatedCost = 0m,
        bool optional = true,
        TimeSpan? openingTime = null,
        TimeSpan? closingTime = null,
        OpeningPeriod[]? weeklyHours = null)
    {
        var (parsedCategory, duration) = ParseActivityDetails(category, durationHours);
        var hours = ParseWeeklyHours(openingTime, closingTime, weeklyHours);
        var location = new GeoLocation(latitude, longitude);

        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        var trip = await FindTripForUpdateAsync(tripId);

        if (trip is null)
        {
            return null;
        }

        var activity = _activityService.AddActivity(
            trip,
            name,
            parsedCategory,
            location,
            duration,
            estimatedCost,
            optional,
            openingTime,
            closingTime);
        activity.WeeklyHours = hours;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return activity;
    }

    private static WeeklyHours? ParseWeeklyHours(
        TimeSpan? openingTime, TimeSpan? closingTime, OpeningPeriod[]? weeklyHours)
    {
        if (weeklyHours is not null && (openingTime.HasValue || closingTime.HasValue))
        {
            throw new ArgumentException("Choose either weekly or daily opening hours.");
        }

        return weeklyHours is null ? null : new WeeklyHours(weeklyHours);
    }

    private static (Category Category, TimeSpan Duration) ParseActivityDetails(string category, double durationHours)
    {
        if (!EnumParser<Category>.TryParseDefined(category, out var parsedCategory))
        {
            throw new ArgumentException("Invalid category.");
        }

        if (!double.IsFinite(durationHours) || durationHours <= 0)
        {
            throw new ArgumentException(
                "Activity duration must be a finite number greater than zero.");
        }

        return (parsedCategory, TimeSpan.FromHours(durationHours));
    }

    private async Task<(Trip Trip, TripActivity Activity)?> FindMemberActivityForUpdateAsync(
        Guid tripId, Guid activityId, Guid userId)
    {
        var trip = await FindTripForUpdateAsync(tripId);
        if (trip is null || !trip.Participants.Any(p => p.UserId == userId))
        {
            return null;
        }

        var activity = trip.Activities.FindById(activityId);
        return activity is null ? null : (trip, activity);
    }

    public async Task<TripActivity?> UpdateActivityAsync(
        Guid tripId, Guid activityId, Guid userId, AddActivityRequest request)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var target = await FindMemberActivityForUpdateAsync(tripId, activityId, userId);
        if (target is null)
        {
            return null;
        }

        var (trip, activity) = target.Value;
        var (category, duration) = ParseActivityDetails(request.Category, request.DurationHours);
        var updated = new TripActivity(
            request.Name, category, new GeoLocation(request.Latitude, request.Longitude),
            duration, request.EstimatedCost, request.Optional, request.OpeningTime, request.ClosingTime)
        {
            Id = activity.Id,
            WeeklyHours = ParseWeeklyHours(request.OpeningTime, request.ClosingTime, request.WeeklyHours)
        };

        if (trip.ScheduledActivities.Any(entry => entry.Activity.Id == activityId)
            && GetActivityTiming(activity) != GetActivityTiming(updated))
        {
            throw new InvalidOperationException(
                "Remove this activity from the calendar before changing its location, duration or opening hours.");
        }

        activity.Name = updated.Name;
        activity.Category = updated.Category;
        activity.Location = updated.Location;
        activity.Duration = updated.Duration;
        activity.EstimatedCost = updated.EstimatedCost;
        activity.IsOptional = updated.IsOptional;
        activity.OpeningTime = updated.OpeningTime;
        activity.ClosingTime = updated.ClosingTime;
        activity.WeeklyHours = updated.WeeklyHours;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return activity;
    }

    public async Task<bool> DeleteActivityAsync(Guid tripId, Guid activityId, Guid userId)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var target = await FindMemberActivityForUpdateAsync(tripId, activityId, userId);
        if (target is null)
        {
            return false;
        }

        _db.Remove(target.Value.Activity);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
        return true;
    }

    public async Task<List<TripActivity>?> GetPrioritizedActivitiesAsync(Guid tripId)
    {
        var activities = await FindTripActivitiesAsync(tripId);

        if (activities is null)
        {
            return null;
        }

        return _activityVotingService.PrioritizeByVotes(activities);
    }

    public async Task<(List<TripActivity>? Activities, string? ValidationError)> GetSelectedActivitiesAsync(
        Guid tripId,
        decimal? budget,
        double? hours)
    {
        var activities = await FindTripActivitiesAsync(tripId);

        if (activities is null)
        {
            return (null, null);
        }

        if (budget < 0)
        {
            return (null, "Budget must be non-negative.");
        }

        if (!hours.HasValue || !double.IsFinite(hours.Value) || hours.Value < 0)
        {
            return (null, "Hours are required and must be non-negative and finite.");
        }

        TimeSpan availableTime;
        try
        {
            availableTime = TimeSpan.FromHours(hours.Value);
        }
        catch (OverflowException)
        {
            return (null, "Hours value is too large.");
        }

        var selectedActivities = _activityVotingService.SelectActivitiesForPlan(
            activities,
            budget,
            availableTime);

        return (selectedActivities, null);
    }

    public async Task<(VoteResultsResponse? Results, string? NotFoundError)> GetVoteResultsAsync(
        Guid tripId,
        Guid activityId,
        Guid? participantId)
    {
        if (!await _db.Trips.AnyAsync(trip => trip.Id == tripId))
        {
            return (null, "Trip not found.");
        }

        var activity = await _db.Trips
            .Where(trip => trip.Id == tripId)
            .SelectMany(trip => trip.Activities)
            .SingleOrDefaultAsync(activity => activity.Id == activityId);

        if (activity is null)
        {
            return (null, "Activity not found in the trip.");
        }

        VoteType? participantVote = null;

        if (participantId.HasValue
            && activity.Votes.TryGetValue(participantId.Value, out var existingVote))
        {
            participantVote = existingVote;
        }

        var results = new VoteResultsResponse(
            _activityVotingService.GetUpvoteCount(activity),
            _activityVotingService.GetDownvoteCount(activity),
            participantVote);

        return (results, null);
    }

    public async Task<List<ScheduledActivity>?> GetScheduleAsync(
        Guid tripId,
        DateTime? date)
    {
        if (!await _db.Trips.AnyAsync(trip => trip.Id == tripId))
        {
            return null;
        }

        var scheduledActivities = await _db.Trips
            .Where(trip => trip.Id == tripId)
            .SelectMany(trip => trip.ScheduledActivities)
            .Include(scheduledActivity => scheduledActivity.Activity)
            .ToListAsync();

        if (date.HasValue)
        {
            return _activitySchedulingService.GetDailySchedule(
                scheduledActivities,
                date.Value);
        }

        return scheduledActivities;
    }

    public async Task<List<TripActivity>?> ImportActivitiesAsync(
        Guid tripId,
        Stream stream)
    {
        var activities =
            await _activityImportService.LoadActivitiesFromJsonAsync(stream);

        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        var trip = await FindTripForUpdateAsync(tripId);

        if (trip is null)
        {
            return null;
        }

        foreach (var activity in activities)
        {
            trip.Activities.Add(activity);
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return activities;
    }

    public async Task VoteAsync(
        Guid tripId,
        Guid participantId,
        Guid activityId,
        VoteType voteType)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        var trip = await FindTripForUpdateAsync(tripId)
            ?? throw new KeyNotFoundException("Trip not found.");

        _activityVotingService.Vote(trip, participantId, activityId, voteType);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task RemoveVoteAsync(
        Guid tripId,
        Guid participantId,
        Guid activityId)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        var trip = await FindTripForUpdateAsync(tripId)
            ?? throw new KeyNotFoundException("Trip not found.");

        if (!_activityVotingService.RemoveVote(trip, participantId, activityId))
        {
            throw new KeyNotFoundException("Vote not found.");
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<int> ApplyRouteAsync(Guid tripId, Guid firstVisitId, CancellationToken cancellationToken)
    {
        // Generation and restoration both create fresh visit IDs. Bind confirmation to the route shown.
        var route = _db.Trips.AsNoTracking().Where(t => t.Id == tripId)
            .SelectMany(t => t.Plan).OrderBy(v => v.ArrivalTime);
        var visits = await route.Include(v => v.Place).ToListAsync(cancellationToken);
        if (visits.Count == 0 || visits[0].Id != firstVisitId)
        {
            throw new InvalidOperationException("The suggested route changed. Reopen the trip to review it.");
        }

        var snapshot = await ReadTripScheduleAsync(tripId, cancellationToken: cancellationToken);
        var additions = await _activitySchedulingService.PrepareRouteAsync(snapshot, visits, cancellationToken);

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var trip = await FindTripForUpdateAsync(tripId)
            ?? throw new KeyNotFoundException("Trip not found.");
        EnsureScheduleUnchanged(CaptureSchedule(snapshot), trip);
        if (!await route.AnyAsync(v => v.Id == firstVisitId, cancellationToken)
            || !PlanService.HasSameRouteInputs(snapshot, trip))
        {
            throw new InvalidOperationException("The route or activities changed. Review the route and try again.");
        }

        foreach (var entry in additions)
        {
            entry.Activity = trip.Activities.Single(a => a.Id == entry.Activity.Id);
            trip.ScheduledActivities.Add(entry);
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return additions.Count;
    }

    public async Task<ScheduledActivity> ScheduleActivityAsync(
        Guid tripId,
        Guid activityId,
        DateTime startTime,
        ScheduleTravelMode travelMode)
    {
        if (activityId == Guid.Empty
            || startTime == default
            || !Enum.IsDefined(travelMode))
        {
            throw new ArgumentException(
                "Valid ActivityId, StartTime and a supported travel mode are required.");
        }

        var snapshot = await ReadTripScheduleAsync(tripId);
        var activity = snapshot.Activities.FindById(activityId)
            ?? throw new KeyNotFoundException("Activity not found in the trip.");
        var scheduleState = CaptureSchedule(snapshot);

        var candidate = await _activitySchedulingService.ScheduleActivityAsync(
            snapshot,
            activity,
            DateTime.SpecifyKind(startTime, DateTimeKind.Unspecified),
            travelMode);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var trip = await FindTripForUpdateAsync(tripId)
            ?? throw new KeyNotFoundException("Trip not found.");
        var currentActivity = trip.Activities.FindById(activityId)
            ?? throw new KeyNotFoundException("Activity not found in the trip.");

        EnsureScheduleUnchanged(scheduleState, trip);
        if (GetActivityTiming(activity) != GetActivityTiming(currentActivity))
        {
            throw new InvalidOperationException(ScheduleChangedMessage);
        }

        candidate.Activity = currentActivity;
        trip.ScheduledActivities.Add(candidate);

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return candidate;
    }

    public async Task<TravelTimePreviewResponse> PreviewTravelTimeAsync(
        Guid tripId,
        Guid userId,
        Guid activityId,
        DateTime startTime,
        ScheduleTravelMode travelMode,
        Guid? scheduledActivityId,
        CancellationToken cancellationToken = default)
    {
        if (activityId == Guid.Empty || startTime == default || !Enum.IsDefined(travelMode))
        {
            throw new ArgumentException("Valid activity, start time and travel mode are required.");
        }

        var trip = await ReadTripScheduleAsync(tripId, userId, cancellationToken);
        var activity = trip.Activities.FindById(activityId)
            ?? throw new KeyNotFoundException("Activity not found in the trip.");
        if (scheduledActivityId.HasValue && !trip.ScheduledActivities.Any(entry =>
                entry.Id == scheduledActivityId && entry.Activity.Id == activityId))
        {
            throw new KeyNotFoundException("Scheduled activity not found.");
        }

        return await _activitySchedulingService.PreviewTravelTimeAsync(
            trip, activity, DateTime.SpecifyKind(startTime, DateTimeKind.Unspecified), travelMode, scheduledActivityId, cancellationToken);
    }

    public async Task RemoveScheduledActivityAsync(
        Guid tripId,
        Guid scheduledActivityId)
    {
        await using var transaction =
            await _db.Database.BeginTransactionAsync();

        var trip = await FindTripForUpdateAsync(tripId)
            ?? throw new KeyNotFoundException("Trip not found.");

        if (!_activitySchedulingService.RemoveScheduledActivity(trip, scheduledActivityId))
        {
            throw new KeyNotFoundException("Scheduled activity not found.");
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task<ScheduledActivity> UpdateScheduledActivityAsync(
        Guid tripId,
        Guid scheduledActivityId,
        DateTime startTime,
        ScheduleTravelMode travelMode)
    {
        var snapshot = await ReadTripScheduleAsync(tripId);
        var scheduleState = CaptureSchedule(snapshot);
        var candidate = await _activitySchedulingService.UpdateScheduledActivityAsync(
            snapshot,
            scheduledActivityId,
            DateTime.SpecifyKind(startTime, DateTimeKind.Unspecified),
            travelMode);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        var trip = await FindTripForUpdateAsync(tripId)
            ?? throw new KeyNotFoundException("Trip not found.");
        var scheduledActivity = trip.ScheduledActivities.FindById(scheduledActivityId)
            ?? throw new KeyNotFoundException("Scheduled activity not found.");

        EnsureScheduleUnchanged(scheduleState, trip);
        scheduledActivity.StartTime = candidate.StartTime;
        scheduledActivity.TravelMode = candidate.TravelMode;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return scheduledActivity;
    }

    private async Task<Trip> ReadTripScheduleAsync(Guid tripId, Guid? userId = null, CancellationToken cancellationToken = default)
    {
        return await _db.Trips
            .AsNoTracking()
            .Include(trip => trip.Activities)
            .Include(trip => trip.ScheduledActivities)
                .ThenInclude(entry => entry.Activity)
            .AsSingleQuery()
            .FirstOrDefaultAsync(trip => trip.Id == tripId
                && (!userId.HasValue || trip.Participants.Any(participant => participant.UserId == userId)), cancellationToken)
            ?? throw new KeyNotFoundException("Trip not found.");
    }

    private static ScheduleState CaptureSchedule(Trip trip)
    {
        var entries = trip.ScheduledActivities
            .OrderBy(entry => entry.Id)
            .Select(entry => new ScheduleEntryState(entry.Id, entry.StartTime, entry.TravelMode, GetActivityTiming(entry.Activity)))
            .ToArray();

        return new ScheduleState(trip.StartDate, trip.EndDate, entries);
    }

    private static void EnsureScheduleUnchanged(ScheduleState snapshot, Trip trip)
    {
        var current = CaptureSchedule(trip);
        if (snapshot.StartDate != current.StartDate
            || snapshot.EndDate != current.EndDate
            || !snapshot.Entries.SequenceEqual(current.Entries))
        {
            throw new InvalidOperationException(ScheduleChangedMessage);
        }
    }

    private static ActivityTiming GetActivityTiming(TripActivity activity)
    {
        return new ActivityTiming(
            activity.Id, activity.Location, activity.Duration, activity.OpeningTime, activity.ClosingTime, activity.WeeklyHours);
    }

    private sealed record ScheduleState(DateTime StartDate, DateTime EndDate, ScheduleEntryState[] Entries);

    private sealed record ScheduleEntryState(Guid Id, DateTime StartTime, ScheduleTravelMode TravelMode, ActivityTiming Activity);

    private sealed record ActivityTiming(
        Guid Id,
        GeoLocation Location,
        TimeSpan Duration,
        TimeSpan? OpeningTime,
        TimeSpan? ClosingTime,
        WeeklyHours? WeeklyHours);

    private Task<List<TripActivity>?> FindTripActivitiesAsync(Guid tripId)
    {
        return _db.Trips
            .Where(trip => trip.Id == tripId)
            .Select(trip => trip.Activities)
            .SingleOrDefaultAsync();
    }

    private async Task<Trip?> FindTripForUpdateAsync(Guid tripId)
    {
        await _db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Trips\" WHERE \"Id\" = {tripId} FOR UPDATE");

        return await _db.Trips
            .Include(trip => trip.Participants)
            .Include(trip => trip.Activities)
            .Include(trip => trip.ScheduledActivities)
                .ThenInclude(scheduledActivity => scheduledActivity.Activity)
            .Include(trip => trip.Budget)
            .AsSplitQuery()
            .FirstOrDefaultAsync(trip => trip.Id == tripId);
    }
}
