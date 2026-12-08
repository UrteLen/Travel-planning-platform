using TravelPlanner.Extensions;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public sealed class StraightLineTravelTimeEstimator : ITravelTimeEstimator
{
    public Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination, double speedKmh)
    {
        return Task.FromResult(TimeSpan.FromHours(origin.DistanceTo(destination) / speedKmh));
    }
}
