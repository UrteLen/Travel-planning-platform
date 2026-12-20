using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public class RecommendationService : IRecommendationService
{
    public const int MinSearchLength = 2;
    public const int SearchRadiusMeters = 10_000;

    private readonly IGooglePlacesClient _placesClient;

    public RecommendationService(IGooglePlacesClient placesClient)
    {
        _placesClient = placesClient;
    }

    public async Task<IReadOnlyList<PlaceSuggestionResponse>> SearchPlacesAsync(
        string? text,
        string? sessionToken,
        bool citiesOnly,
        CancellationToken cancellationToken)
    {
        var input = text?.Trim() ?? string.Empty;

        if (input.Length < MinSearchLength)
        {
            return Array.Empty<PlaceSuggestionResponse>();
        }

        return await _placesClient.AutocompletePlacesAsync(input, sessionToken, citiesOnly, cancellationToken);
    }

    public async Task<PlaceLocationResponse> GetPlaceLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken,
        bool includeHours = false)
    {
        if (string.IsNullOrWhiteSpace(placeId))
        {
            throw new ArgumentException("Place id is required.");
        }

        return await _placesClient.GetPlaceLocationAsync(placeId.Trim(), sessionToken, cancellationToken, includeHours);
    }

    public async Task<IReadOnlyList<RecommendationResponse>> GetRecommendationsAsync(
        double latitude,
        double longitude,
        RecommendationCategory category,
        CancellationToken cancellationToken)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            throw new ArgumentException("Coordinates are out of range.");
        }

        if (!Enum.IsDefined(category))
        {
            throw new ArgumentException("Unknown recommendation category.");
        }

        var places = await _placesClient.SearchPlacesAsync(
            category.ToSearchText(),
            latitude,
            longitude,
            SearchRadiusMeters,
            cancellationToken);

        return places
            .OrderByDescending(place => place.Rating ?? 0)
            .ThenByDescending(place => place.RatingCount ?? 0)
            .ThenBy(place => place.Name)
            .ToList();
    }
}