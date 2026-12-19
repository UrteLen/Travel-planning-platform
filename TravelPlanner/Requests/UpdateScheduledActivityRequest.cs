using TravelPlanner.Enums;

namespace TravelPlanner.Requests;

public record UpdateScheduledActivityRequest(
    DateTime StartTime,
    ScheduleTravelMode TravelMode);
