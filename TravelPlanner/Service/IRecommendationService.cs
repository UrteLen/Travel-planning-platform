using TravelPlanner.Enums;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public interface IRecommendationService
{
    Task<IReadOnlyList<PlaceSuggestionResponse>> SearchPlacesAsync(
        string? text,
        string? sessionToken,
        bool citiesOnly,
        CancellationToken cancellationToken);

    Task<PlaceLocationResponse> GetCityLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RecommendationResponse>> GetRecommendationsAsync(
        double latitude,
        double longitude,
        RecommendationCategory category,
        CancellationToken cancellationToken);
}