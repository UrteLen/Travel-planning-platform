using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public interface IGooglePlacesClient
{
    Task<IReadOnlyList<PlaceSuggestionResponse>> AutocompletePlacesAsync(
        string input,
        string? sessionToken,
        bool citiesOnly,
        CancellationToken cancellationToken);

    Task<PlaceLocationResponse> GetPlaceLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken,
        bool includeHours = false);

    Task<IReadOnlyList<RecommendationResponse>> SearchPlacesAsync(
        string textQuery,
        double latitude,
        double longitude,
        int radiusMeters,
        CancellationToken cancellationToken);
}