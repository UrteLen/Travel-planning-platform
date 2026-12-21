using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public class TripService : ITripSummarySource, ITripService
{
    private readonly TravelPlannerDbContext _db;

    public TripService(TravelPlannerDbContext db)
    {
        _db = db;
    }

    public async Task<(Trip? Trip, string? ValidationError)> CreateTripAsync(
        string name,
        string destination,
        DateTime startDate,
        DateTime endDate,
        string organizerName,
        Guid? userId = null,
        double? destinationLatitude = null,
        double? destinationLongitude = null)
    {
        if (string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(destination)
            || string.IsNullOrWhiteSpace(organizerName))
        {
            return (null, "Name, destination and organizer name are required");
        }

        if (endDate < startDate)
        {
            return (null, "End date cannot be earlier than start date");
        }

        if (startDate.Date < DateTime.Today)
        {
            return (null, "Start date cannot be in the past");
        }

        if (destinationLatitude.HasValue != destinationLongitude.HasValue)
        {
            return (null, "Provide both destination latitude and longitude, or neither");
        }

        if (destinationLatitude is < -90 or > 90 || destinationLongitude is < -180 or > 180)
        {
            return (null, "Destination coordinates are out of range");
        }

        var organizer = new Participant
        {
            Name = organizerName,
            Role = UserRole.Organizer,
            UserId = userId
        };

        var trip = new Trip
        {
            Name = name,
            Destination = destination,
            DestinationLatitude = destinationLatitude,
            DestinationLongitude = destinationLongitude,
            StartDate = DateTime.SpecifyKind(startDate, DateTimeKind.Utc),
            EndDate = DateTime.SpecifyKind(endDate, DateTimeKind.Utc),
            InviteCode = GenerateInviteCode(),
            Participants = new List<Participant> { organizer }
        };

        _db.Trips.Add(trip);
        await _db.SaveChangesAsync();
        return (trip, null);
    }

    public async Task<Trip?> JoinTripAsync(
        string inviteCode,
        string participantName,
        UserRole role = UserRole.Participant,
        Guid? userId = null)
    {
        var trip = await FindTripByCodeForUpdateAsync(inviteCode);

        if (trip is null)
        {
            return null;
        }

        try
        {   
            if (userId is not null && trip.Participants.Any(p => p.UserId == userId))
            {
                return trip;
            }
            var newParticipant = new Participant
            {
                Name = participantName,
                Role = role,
                UserId = userId
            };

            trip.Participants.Add(newParticipant);
            await SaveChangesAsync();
            return trip;
        }
        finally
        {
            await RollbackTransactionAsync();
        }
    }

    public async Task<Trip?> FindTripByCodeAsync(string inviteCode)
    {
        return await TripsWithDetails()
            .FirstOrDefaultAsync(trip => trip.InviteCode == inviteCode);
    }

    public async Task<Trip?> FindTripForBudgetByCodeAsync(string inviteCode)
    {
        return await _db.Trips
            .AsNoTracking()
            .Include(trip => trip.Participants)
            .Include(trip => trip.Budget)
                .ThenInclude(budget => budget.Expenses)
                    .ThenInclude(expense => expense.Participant)
            .AsSplitQuery()
            .FirstOrDefaultAsync(trip => trip.InviteCode == inviteCode);
    }

    public async Task<Trip?> FindTripForSummaryByIdAsync(Guid tripId)
    {
        return await _db.Trips
            .AsNoTracking()
            .Include(trip => trip.Participants)
            .Include(trip => trip.Activities)
            .Include(trip => trip.ScheduledActivities)
                .ThenInclude(scheduledActivity => scheduledActivity.Activity)
            .Include(trip => trip.Budget)
                .ThenInclude(budget => budget.Expenses)
                    .ThenInclude(expense => expense.Participant)
            .Include(trip => trip.Plan)
                .ThenInclude(visit => visit.Place)
            .AsSplitQuery()
            .FirstOrDefaultAsync(trip => trip.Id == tripId);
    }

    public async Task<Trip?> FindTripByIdAsync(Guid tripId)
    {
        return await TripsWithDetails()
            .FirstOrDefaultAsync(trip => trip.Id == tripId);
    }
    public async Task<List<Trip>> FindTripsByUserAsync(Guid userId)
    {
        return await _db.Trips
            .AsNoTracking()
            .Include(trip => trip.Participants)
            .Where(trip => trip.Participants.Any(p => p.UserId == userId))
            .OrderByDescending(trip => trip.StartDate)
            .ToListAsync();
    }
    public async Task<Trip?> FindTripSnapshotForRoutingAsync(
        Guid tripId, Guid userId, CancellationToken cancellationToken)
    {
        return await _db.Trips.AsNoTracking()
            .Include(trip => trip.Activities)
            .SingleOrDefaultAsync(trip => trip.Id == tripId &&
                trip.Participants.Any(member => member.UserId == userId), cancellationToken);
    }
    public async Task<Trip?> FindTripByIdForUpdateAsync(Guid tripId)
    {
        await _db.Database.BeginTransactionAsync();

        Trip? trip;

        try
        {
            await _db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM \"Trips\" WHERE \"Id\" = {tripId} FOR UPDATE");

            trip = await FindTripByIdAsync(tripId);
        }
        catch
        {
            await RollbackTransactionAsync();
            throw;
        }

        if (trip is null)
        {
            await RollbackTransactionAsync();
        }

        return trip;
    }

    public async Task<Trip?> FindTripByCodeForUpdateAsync(string inviteCode)
    {
        await _db.Database.BeginTransactionAsync();

        Trip? trip;

        try
        {
            await _db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM \"Trips\" WHERE \"InviteCode\" = {inviteCode} FOR UPDATE");

            trip = await FindTripByCodeAsync(inviteCode);
        }
        catch
        {
            await RollbackTransactionAsync();
            throw;
        }

        if (trip is null)
        {
            await RollbackTransactionAsync();
        }

        return trip;
    }

    // Saves and releases the lock. Call RollbackTransactionAsync in finally
    // to release an unfinished transaction on validation errors or early returns.
    public async Task SaveChangesAsync()
    {
        var transaction = _db.Database.CurrentTransaction;

        try
        {
            await _db.SaveChangesAsync();

            if (transaction is not null)
            {
                await transaction.CommitAsync();
            }
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public async Task RollbackTransactionAsync()
    {
        var transaction = _db.Database.CurrentTransaction;

        if (transaction is not null)
        {
            try
            {
                await transaction.RollbackAsync();
            }
            finally
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public string GenerateInviteCode()
    {
        return Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }

    private IQueryable<Trip> TripsWithDetails()
    {
        return _db.Trips
            .Include(trip => trip.Participants)
            .Include(trip => trip.Activities)
            .Include(trip => trip.ScheduledActivities)
                .ThenInclude(scheduledActivity => scheduledActivity.Activity)
            .Include(trip => trip.Budget)
                .ThenInclude(budget => budget.Expenses)
                    .ThenInclude(expense => expense.Participant)
            .Include(trip => trip.Plan)
                .ThenInclude(visit => visit.Place)
            .AsSplitQuery();
    }
}
