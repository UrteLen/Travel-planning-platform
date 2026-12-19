namespace TravelPlanner.Responses;

public record TravelTimeLegResponse(string From, string To, double DurationMinutes);

public record TravelTimePreviewResponse(IReadOnlyList<TravelTimeLegResponse> Legs);
