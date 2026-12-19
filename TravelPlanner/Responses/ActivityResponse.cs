using TravelPlanner.Enums;
using TravelPlanner.Models;

namespace TravelPlanner.Responses;

public record ActivityResponse(
    Guid Id,
    string Name,
    Category Category,
    GeoLocationResponse Location,
    TimeSpan Duration,
    decimal EstimatedCost,
    bool IsOptional,
    TimeSpan? OpeningTime,
    TimeSpan? ClosingTime,
    OpeningPeriod[]? WeeklyHours = null)
{
    public static ActivityResponse FromActivity(TripActivity activity)
    {
        return new ActivityResponse(
            activity.Id,
            activity.Name,
            activity.Category,
            new GeoLocationResponse(activity.Location.Latitude, activity.Location.Longitude),
            activity.Duration,
            activity.EstimatedCost,
            activity.IsOptional,
            activity.OpeningTime,
            activity.ClosingTime,
            activity.WeeklyHours?.Periods.ToArray());
    }
}
