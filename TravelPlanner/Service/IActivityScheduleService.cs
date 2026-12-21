using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public interface IActivityScheduleService
{
    Task<List<ScheduledActivity>?> GetScheduleAsync(
        Guid tripId,
        DateTime? date);

    Task<int> ApplyRouteAsync(Guid tripId, Guid firstVisitId, CancellationToken cancellationToken);

    Task<ScheduledActivity> ScheduleActivityAsync(
        Guid tripId,
        Guid activityId,
        DateTime startTime,
        ScheduleTravelMode travelMode);

    Task<TravelTimePreviewResponse> PreviewTravelTimeAsync(
        Guid tripId,
        Guid userId,
        Guid activityId,
        DateTime startTime,
        ScheduleTravelMode travelMode,
        Guid? scheduledActivityId,
        CancellationToken cancellationToken = default);

    Task RemoveScheduledActivityAsync(
        Guid tripId,
        Guid scheduledActivityId);

    Task<ScheduledActivity> UpdateScheduledActivityAsync(
        Guid tripId,
        Guid scheduledActivityId,
        DateTime startTime,
        ScheduleTravelMode travelMode);
}
