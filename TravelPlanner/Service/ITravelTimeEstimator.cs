using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface ITravelTimeEstimator
{
    Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination, double speedKmh);
}
