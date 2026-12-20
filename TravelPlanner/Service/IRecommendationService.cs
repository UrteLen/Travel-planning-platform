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

    Task<PlaceLocationResponse> GetPlaceLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken,
        bool includeHours = false);

    Task<IReadOnlyList<RecommendationResponse>> GetRecommendationsAsync(
        double latitude,
        double longitude,
        RecommendationCategory category,
        CancellationToken cancellationToken);
}