using TravelPlanner.Enums;

namespace TravelPlanner.Requests;

public record ScheduleActivityRequest(
    Guid ActivityId,
    DateTime StartTime,
    ScheduleTravelMode TravelMode);
