using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface ITripService
{
    Task<Trip?> FindTripByCodeForUpdateAsync(string inviteCode);

    Task<Trip?> FindTripForBudgetByCodeAsync(string inviteCode);

    Task SaveChangesAsync();

    Task RollbackTransactionAsync();
    Task<Trip?> FindTripByIdForUpdateAsync(Guid tripId);
    Task<Trip?> FindTripSnapshotForRoutingAsync(Guid tripId, Guid userId, CancellationToken cancellationToken);
}