using TravelPlanner.Models;

namespace TravelPlanner.Responses;

public record PlaceLocationResponse(string PlaceId, string Name, double Latitude, double Longitude,
    OpeningPeriod[]? WeeklyHours = null);