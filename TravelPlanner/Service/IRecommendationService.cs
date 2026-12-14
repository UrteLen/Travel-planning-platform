using TravelPlanner.Enums;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public interface IRecommendationService
{
    Task<IReadOnlyList<PlaceSuggestionResponse>> SearchCitiesAsync(
        string? text,
        string? sessionToken,
        CancellationToken cancellationToken);

    Task<PlaceLocationResponse> GetCityLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RecommendationResponse>> GetRecommendationsAsync(
        double latitude,
        double longitude,
        RecommendationCategory category,
        double? minRating,
        CancellationToken cancellationToken);
}