using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Responses;
using TravelPlanner.Extensions;

namespace TravelPlanner.Service;

public class PlanService
{
    private readonly TripService _tripService;
    private readonly DayPlanningService _dayPlanningService;
    private readonly TripVersionService _versionService;
    private readonly TravelPlannerDbContext _db;

    public PlanService(
        TripService tripService,
        DayPlanningService dayPlanningService,
        TripVersionService versionService,
        TravelPlannerDbContext db)
    {
        _tripService = tripService;
        _dayPlanningService = dayPlanningService;
        _versionService = versionService;
        _db = db;
    }

    public async Task<(List<PlannedVisit>? Plan, string? ValidationError)> GeneratePlanAsync(
        Guid tripId,
        double startLatitude,
        double startLongitude,
        DateTime startTime,
        double speedKmh,
        string changedBy)
    {
        var trip = await _tripService.FindTripByIdForUpdateAsync(tripId);

        if (trip is null)
        {
            return (null, null);
        }

        try
        {
            if (speedKmh <= 0)
            {
                return (null, "Speed must be positive");
            }

            GeoLocation start;
            try
            {
                start = new GeoLocation(startLatitude, startLongitude);
            }
            catch (ArgumentOutOfRangeException)
            {
                return (null, "Invalid start coordinates");
            }

            var places = trip.Activities.Select(ToPlace).ToList();
            trip.Plan = _dayPlanningService.DayPlan(
                places,
                start,
                DateTime.SpecifyKind(startTime, DateTimeKind.Unspecified),
                speedKmh);

            await _versionService.SaveVersionAsync(
                trip.Id,
                trip.Budget,
                trip.Plan,
                trip.Activities,
                changedBy);
            await _tripService.SaveChangesAsync();

            return (trip.Plan, null);
        }
        finally
        {
            await _tripService.RollbackTransactionAsync();
        }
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
                    visit.DepartureTime))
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
                .Select(visit => new PlannedVisit(visit.Place.Clone(), visit.ArrivalTime, visit.DepartureTime))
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
        return plan.Order().Select(v => new PlannedVisitResponse(v.Place.Name, v.ArrivalTime, v.DepartureTime)).ToList();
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
            Name = activity.Name,
            Location = activity.Location,
            VisitDuration = activity.Duration,
            WeeklyHours = activity.WeeklyHours,
            OpeningTime = activity.OpeningTime ?? TimeSpan.Zero,
            ClosingTime = activity.ClosingTime ?? TimeSpan.Zero
        };
    }
}
