using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface ITripService
{
    Task<Trip?> FindTripByCodeForUpdateAsync(string inviteCode);

    Task<Trip?> FindTripForBudgetByCodeAsync(string inviteCode);

    Task SaveChangesAsync();

    Task RollbackTransactionAsync();
}