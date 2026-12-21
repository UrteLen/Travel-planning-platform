using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public class DayPlanningService
{
    private readonly IVisitScheduler _scheduler;
    private readonly ITravelTimeEstimator _travelTimeEstimator;

    public DayPlanningService(IVisitScheduler scheduler, ITravelTimeEstimator travelTimeEstimator)
    {
        _scheduler = scheduler;
        _travelTimeEstimator = travelTimeEstimator;
    }

    public async Task<List<PlannedVisit>> DayPlanAsync(
        IEnumerable<Place> places,
        GeoLocation startLocation,
        DateTime startTime,
        ScheduleTravelMode travelMode,
        TimeZoneInfo? timeZone,
        CancellationToken cancellationToken)
    {
        var plan = new List<PlannedVisit>();
        cancellationToken.ThrowIfCancellationRequested();
        var remaining = places.Where(_scheduler.CanFitVisit).ToList();
        var currentLocation = startLocation;
        var currentTime = startTime;

        while (remaining.Count > 0)
        {
            PlannedVisit? next = null;
            foreach (var place in remaining.OrderBy(place => currentLocation.DistanceTo(place.Location)))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var travelTime = currentLocation.Equals(place.Location)
                    ? TimeSpan.Zero
                    : await _travelTimeEstimator.EstimateAsync(
                        currentLocation, place.Location, travelMode, currentTime, timeZone, cancellationToken);

                // PostgreSQL stores microseconds. Never truncate an arrival into the preceding travel leg.
                var arrival = currentTime + travelTime;
                var remainder = arrival.Ticks % TimeSpan.TicksPerMicrosecond;
                if (remainder != 0)
                {
                    arrival = arrival.AddTicks(TimeSpan.TicksPerMicrosecond - remainder);
                }

                if (_scheduler.TrySchedule(arrival, place, out var start, out var end))
                {
                    next = new PlannedVisit(place, start, end) { TravelMode = travelMode };
                    break;
                }
            }

            if (next is null)
            {
                break;
            }

            plan.Add(next);
            remaining.Remove(next.Place);
            currentLocation = next.Place.Location;
            currentTime = next.DepartureTime;
        }

        return plan;
    }
}
