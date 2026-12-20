using TravelPlanner.Models;

namespace TravelPlanner.Service;

public interface IVisitScheduler
{
    bool CanFitVisit(Place place);
    bool TrySchedule(DateTime arrival, Place place, out DateTime start, out DateTime end);
}
