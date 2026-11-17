using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public interface IGooglePlacesClient
{
    Task<IReadOnlyList<PlaceSuggestionResponse>> AutocompleteCitiesAsync(
        string input,
        string? sessionToken,
        CancellationToken cancellationToken);

    Task<PlaceLocationResponse> GetPlaceLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RecommendationResponse>> SearchPlacesAsync(
        string textQuery,
        double latitude,
        double longitude,
        int radiusMeters,
        CancellationToken cancellationToken);
}