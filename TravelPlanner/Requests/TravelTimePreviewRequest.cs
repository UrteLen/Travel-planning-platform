using TravelPlanner.Enums;

namespace TravelPlanner.Requests;

public record TravelTimePreviewRequest(
    Guid ActivityId,
    DateTime StartTime,
    ScheduleTravelMode TravelMode,
    Guid? ScheduledActivityId);
