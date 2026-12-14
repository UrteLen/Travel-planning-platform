using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public class RecommendationService : IRecommendationService
{
    public const int MinCitySearchLength = 2;
    public const int SearchRadiusMeters = 10_000;

    private readonly IGooglePlacesClient _placesClient;

    public RecommendationService(IGooglePlacesClient placesClient)
    {
        _placesClient = placesClient;
    }

    public async Task<IReadOnlyList<PlaceSuggestionResponse>> SearchCitiesAsync(
        string? text,
        string? sessionToken,
        CancellationToken cancellationToken)
    {
        var input = text?.Trim() ?? string.Empty;

        if (input.Length < MinCitySearchLength)
        {
            return Array.Empty<PlaceSuggestionResponse>();
        }

        return await _placesClient.AutocompleteCitiesAsync(input, sessionToken, cancellationToken);
    }

    public async Task<PlaceLocationResponse> GetCityLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(placeId))
        {
            throw new ArgumentException("Place id is required.");
        }

        return await _placesClient.GetPlaceLocationAsync(placeId.Trim(), sessionToken, cancellationToken);
    }

    public async Task<IReadOnlyList<RecommendationResponse>> GetRecommendationsAsync(
        double latitude,
        double longitude,
        RecommendationCategory category,
        double? minRating,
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

        if (minRating is < 0 or > 5)
        {
            throw new ArgumentException("Minimum rating must be between 0 and 5.");
        }

        var places = await _placesClient.SearchPlacesAsync(
            category.ToSearchText(),
            latitude,
            longitude,
            SearchRadiusMeters,
            cancellationToken);

        return places
            .Where(place => minRating is null || place.Rating >= minRating)
            .OrderByDescending(place => place.Rating ?? 0)
            .ThenByDescending(place => place.RatingCount ?? 0)
            .ThenBy(place => place.Name)
            .ToList();
    }
}