using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Exceptions;
using TravelPlanner.Extensions;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public class PlanService
{
    private readonly ITripService _tripService;
    private readonly DayPlanningService _dayPlanningService;
    private readonly ITripVersionService _versionService;
    private readonly TravelPlannerDbContext _db;

    public PlanService(
        ITripService tripService,
        DayPlanningService dayPlanningService,
        ITripVersionService versionService,
        TravelPlannerDbContext db)
    {
        _tripService = tripService;
        _dayPlanningService = dayPlanningService;
        _versionService = versionService;
        _db = db;
    }

    public async Task<List<PlannedVisit>?> GeneratePlanAsync(
        Guid tripId, Guid userId, GeneratePlanRequest request, CancellationToken cancellationToken)
    {
        var snapshot = await _tripService.FindTripSnapshotForRoutingAsync(tripId, userId, cancellationToken);
        if (snapshot is null)
        {
            return null;
        }

        if (request.StartTime.Date < snapshot.StartDate.Date || request.StartTime.Date > snapshot.EndDate.Date)
        {
            throw new RouteOutsideTripDatesException("The route must start within the trip dates.");
        }

        var start = new GeoLocation(request.StartLatitude, request.StartLongitude);
        var plan = await _dayPlanningService.DayPlanAsync(
            snapshot.Activities.Select(ToPlace),
            start,
            DateTime.SpecifyKind(request.StartTime, DateTimeKind.Unspecified),
            request.TravelMode,
            snapshot.GetTravelTimeZone(request.TravelMode, start),
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        if (plan.Count > 0 && plan[^1].DepartureTime > snapshot.EndDate.Date.AddDays(1))
        {
            throw new RouteOutsideTripDatesException("The route ends after the trip. Choose an earlier start time.");
        }

        var trip = await _tripService.FindTripByIdForUpdateAsync(tripId);
        if (trip is null)
        {
            return null;
        }

        try
        {
            if (!trip.Participants.Any(member => member.UserId == userId))
            {
                return null;
            }

            if (!HasSameRouteInputs(snapshot, trip))
            {
                throw new RouteInputsChangedException();
            }

            trip.Plan = plan;
            await _versionService.SaveVersionAsync(
                trip.Id,
                trip.Budget,
                trip.Plan,
                trip.Activities,
                request.ChangedBy);
            await _tripService.SaveChangesAsync();

            return trip.Plan;
        }
        finally
        {
            await _tripService.RollbackTransactionAsync();
        }
    }

    internal static bool HasSameRouteInputs(Trip snapshot, Trip current)
    {
        var routeInputs = (TripActivity activity) => (
            activity.Id, activity.Name, activity.Location, activity.Duration,
            activity.OpeningTime, activity.ClosingTime, activity.WeeklyHours);

        return snapshot.StartDate.Date == current.StartDate.Date
            && snapshot.EndDate.Date == current.EndDate.Date
            && snapshot.DestinationLatitude == current.DestinationLatitude
            && snapshot.DestinationLongitude == current.DestinationLongitude
            && snapshot.Activities.OrderBy(a => a.Id).Select(routeInputs)
                .SequenceEqual(current.Activities.OrderBy(a => a.Id).Select(routeInputs));
    }

    public async Task<List<PlannedVisitResponse>?> GetPlanAsync(Guid tripId)
    {
        return await _db.Trips
            .Where(trip => trip.Id == tripId)
            .Select(trip => trip.Plan
                .OrderBy(visit => visit.ArrivalTime)
                .ThenBy(visit => visit.DepartureTime)
                .Select(visit => new PlannedVisitResponse(
                    visit.Place.Name,
                    visit.ArrivalTime,
                    visit.DepartureTime,
                    visit.Id,
                    visit.Place.SourceActivityId,
                    visit.TravelMode))
                .ToList())
            .SingleOrDefaultAsync();
    }

    public async Task<TripVersion?> RestoreVersionAsync(
        Guid tripId,
        int versionNumber,
        string changedBy)
    {
        var trip = await _tripService.FindTripByIdForUpdateAsync(tripId);

        if (trip is null)
        {
            return null;
        }

        try
        {
            var version = await _versionService.RestoreAsync(trip.Id, versionNumber, changedBy);

            trip.Plan = version.PlanSnapshot
                .Select(visit => new PlannedVisit(visit.Place.Clone(), visit.ArrivalTime, visit.DepartureTime)
                {
                    TravelMode = visit.TravelMode
                })
                .ToList();

            RestoreBudget(trip, version.BudgetSnapshot);
            RestoreActivities(trip, version.ActivitiesSnapshot);
            await _tripService.SaveChangesAsync();

            return version;
        }
        finally
        {
            await _tripService.RollbackTransactionAsync();
        }
    }

    public static List<PlannedVisitResponse> ToResponseList(List<PlannedVisit> plan)
    {
        return plan.Order().Select(v => new PlannedVisitResponse(
            v.Place.Name, v.ArrivalTime, v.DepartureTime, v.Id, v.Place.SourceActivityId, v.TravelMode)).ToList();
    }

    // Updates the trip's existing budget instead of replacing it,
    // because EF Core is already tracking it and its participants.
    private static void RestoreBudget(Trip trip, Budget snapshot)
    {
        trip.Budget.CategoryLimits = new Dictionary<Category, decimal>(snapshot.CategoryLimits);
        trip.Budget.Expenses.Clear();

        foreach (var expense in snapshot.Expenses)
        {
            var participant = trip.Participants.FindById(expense.Participant.Id);
            if (participant is not null)
            {
                trip.Budget.Expenses.Add(new ExpenseEntry(expense.Amount, expense.Category, expense.Date, participant));
            }
        }
    }

    // Updates activities that still exist, re-adds deleted ones and removes ones
    // that did not exist in the snapshot. Same ids are kept so votes and schedules still match.
    private static void RestoreActivities(Trip trip, List<TripActivity> snapshot)
    {
        var snapshotIds = snapshot.Select(a => a.Id).ToHashSet();
        trip.Activities.RemoveAll(a => !snapshotIds.Contains(a.Id));

        foreach (var saved in snapshot)
        {
            var current = trip.Activities.FindById(saved.Id);
            if (current is null)
            {
                trip.Activities.Add(saved.Clone());
                continue;
            }

            current.Name = saved.Name;
            current.Category = saved.Category;
            current.Location = saved.Location;
            current.Duration = saved.Duration;
            current.EstimatedCost = saved.EstimatedCost;
            current.IsOptional = saved.IsOptional;
            current.WeeklyHours = saved.WeeklyHours;
            current.OpeningTime = saved.OpeningTime;
            current.ClosingTime = saved.ClosingTime;
            current.Votes = new Dictionary<Guid, VoteType>(saved.Votes);
        }
    }

    private static Place ToPlace(TripActivity activity)
    {
        return new Place
        {
            SourceActivityId = activity.Id,
            Name = activity.Name,
            Location = activity.Location,
            VisitDuration = activity.Duration,
            WeeklyHours = activity.WeeklyHours,
            OpeningTime = activity.OpeningTime ?? TimeSpan.Zero,
            ClosingTime = activity.ClosingTime ?? TimeSpan.Zero
        };
    }
}
