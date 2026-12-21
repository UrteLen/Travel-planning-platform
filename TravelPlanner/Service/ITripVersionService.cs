using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface ITripVersionService
{
    Task<TripVersion> SaveVersionAsync(
        Guid tripId,
        Budget budget,
        List<PlannedVisit> plan,
        List<TripActivity> activities,
        string changedBy);
    Task<TripVersion> RestoreAsync(Guid tripId, int versionNumber, string changedBy);
}