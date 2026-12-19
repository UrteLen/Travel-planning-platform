using TravelPlanner.Enums;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface ITravelTimeEstimator
{
    Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination, ScheduleTravelMode travelMode,
        DateTime departureTime,
        TimeZoneInfo? timeZone = null,
        CancellationToken cancellationToken = default);
}
