using TravelPlanner.Exceptions;
using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public sealed class StraightLineTravelTimeEstimator : ITravelTimeEstimator
{
    public Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination, ScheduleTravelMode travelMode,
        DateTime departureTime,
        TimeZoneInfo? timeZone = null,
        CancellationToken cancellationToken = default)
    {
        if (origin.Equals(destination))
        {
            return Task.FromResult(TimeSpan.Zero);
        }

        double speedKmh = travelMode switch
        {
            ScheduleTravelMode.Walk => 5,
            ScheduleTravelMode.Drive => 40,
            ScheduleTravelMode.Transit => throw new TravelTimeUnavailableException(),
            _ => throw new ArgumentOutOfRangeException(nameof(travelMode))
        };

        return Task.FromResult(TimeSpan.FromHours(origin.DistanceTo(destination) / speedKmh));
    }
}
