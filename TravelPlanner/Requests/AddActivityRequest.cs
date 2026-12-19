using TravelPlanner.Models;

namespace TravelPlanner.Requests;

public record AddActivityRequest(
    string Name,
    string Category,
    double Latitude,
    double Longitude,
    double DurationHours,
    decimal EstimatedCost = 0m,
    bool Optional = true,
    TimeSpan? OpeningTime = null,
    TimeSpan? ClosingTime = null,
    OpeningPeriod[]? WeeklyHours = null);
