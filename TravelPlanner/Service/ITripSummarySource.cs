using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface ITripSummarySource
{
    Task<Trip?> FindTripForSummaryByIdAsync(Guid tripId);
}
