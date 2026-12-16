namespace TravelPlanner.Responses;

public record RecommendationResponse(
    string PlaceId,
    string Name,
    string Address,
    double Latitude,
    double Longitude,
    double? Rating,
    int? RatingCount);