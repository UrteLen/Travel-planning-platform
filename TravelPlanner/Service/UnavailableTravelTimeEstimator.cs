using TravelPlanner.Enums;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public sealed class UnavailableTravelTimeEstimator : ITravelTimeEstimator
{
    public Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination, ScheduleTravelMode travelMode,
        DateTime departureTime,
        TimeZoneInfo? timeZone = null,
        CancellationToken cancellationToken = default)
    {
        throw new TravelTimeUnavailableException();
    }
}
