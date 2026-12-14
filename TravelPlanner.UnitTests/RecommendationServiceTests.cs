using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class RecommendationServiceTests
{
    private readonly FakePlacesClient _client = new();
    private readonly RecommendationService _service;

    public RecommendationServiceTests()
    {
        _service = new RecommendationService(_client);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static RecommendationResponse CreatePlace(string name, double? rating, int? ratingCount)
    {
        return new RecommendationResponse($"id-{name}", name, "Address", 54.68, 25.28, rating, ratingCount);
    }

    [Fact]
    public async Task GetRecommendationsAsync_SortsByRatingThenByRatingCountAndPutsUnratedLast()
    {
        _client.Places.Add(CreatePlace("A", 4.5, 10));
        _client.Places.Add(CreatePlace("B", 4.8, 5));
        _client.Places.Add(CreatePlace("C", null, null));
        _client.Places.Add(CreatePlace("D", 4.5, 100));

        var result = await _service.GetRecommendationsAsync(54.68, 25.28, RecommendationCategory.Food, null, Token);

        Assert.Equal(new[] { "B", "D", "A", "C" }, result.Select(place => place.Name));
    }

    [Fact]
    public async Task GetRecommendationsAsync_SearchesWithTheTextOfTheCategory()
    {
        await _service.GetRecommendationsAsync(54.68, 25.28, RecommendationCategory.Accommodation, null, Token);

        Assert.Equal("hotels", _client.LastTextQuery);
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenCoordinatesAreOutOfRange_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(95, 25.28, RecommendationCategory.Food, null, Token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(54.68, 200, RecommendationCategory.Food, null, Token));
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenCategoryIsUnknown_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(54.68, 25.28, (RecommendationCategory)99, null, Token));
    }

    [Fact]
    public async Task SearchCitiesAsync_WhenInputIsTooShort_ReturnsEmptyWithoutCallingGoogle()
    {
        var result = await _service.SearchCitiesAsync(" v ", null, Token);

        Assert.Empty(result);
        Assert.Equal(0, _client.AutocompleteCalls);
    }

    [Fact]
    public async Task SearchCitiesAsync_TrimsInputBeforeCallingGoogle()
    {
        _client.Suggestions.Add(new PlaceSuggestionResponse("id-1", "Vilnius, Lithuania"));

        var result = await _service.SearchCitiesAsync("  vil  ", "session", Token);

        Assert.Single(result);
        Assert.Equal("vil", _client.LastAutocompleteInput);
    }

    [Fact]
    public async Task GetCityLocationAsync_WhenPlaceIdIsEmpty_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetCityLocationAsync("  ", null, Token));
    }

    [Fact]
    public void ToSearchText_ReturnsDifferentTextForEachCategory()
    {
        Assert.Equal("restaurants", RecommendationCategory.Food.ToSearchText());
        Assert.Equal("hotels", RecommendationCategory.Accommodation.ToSearchText());
        Assert.Equal("tourist attractions", RecommendationCategory.Activities.ToSearchText());
    }

    [Fact]
    public void ToSearchText_WhenCategoryIsUnknown_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ((RecommendationCategory)99).ToSearchText());
    }

    [Fact]
    public async Task GetRecommendationsAsync_WithMinRating_KeepsOnlyPlacesWithEnoughRating()
    {
        _client.Places.Add(CreatePlace("Low", 3.9, 10));
        _client.Places.Add(CreatePlace("Edge", 4.0, 10));
        _client.Places.Add(CreatePlace("High", 4.7, 10));
        _client.Places.Add(CreatePlace("Unrated", null, null));

        var result = await _service.GetRecommendationsAsync(54.68, 25.28, RecommendationCategory.Food, 4.0, Token);

        Assert.Equal(new[] { "High", "Edge" }, result.Select(place => place.Name));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(5.1)]
    public async Task GetRecommendationsAsync_WhenMinRatingIsOutOfRange_ThrowsArgumentException(double minRating)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(54.68, 25.28, RecommendationCategory.Food, minRating, Token));
    }

    private sealed class FakePlacesClient : IGooglePlacesClient
    {
        public List<PlaceSuggestionResponse> Suggestions { get; } = new();
        public List<RecommendationResponse> Places { get; } = new();
        public int AutocompleteCalls { get; private set; }
        public string? LastAutocompleteInput { get; private set; }
        public string? LastTextQuery { get; private set; }

        public Task<IReadOnlyList<PlaceSuggestionResponse>> AutocompleteCitiesAsync(
            string input,
            string? sessionToken,
            CancellationToken cancellationToken)
        {
            AutocompleteCalls++;
            LastAutocompleteInput = input;

            return Task.FromResult<IReadOnlyList<PlaceSuggestionResponse>>(Suggestions);
        }

        public Task<PlaceLocationResponse> GetPlaceLocationAsync(
            string placeId,
            string? sessionToken,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new PlaceLocationResponse(placeId, "Vilnius", 54.6872, 25.2797));
        }

        public Task<IReadOnlyList<RecommendationResponse>> SearchPlacesAsync(
            string textQuery,
            double latitude,
            double longitude,
            int radiusMeters,
            CancellationToken cancellationToken)
        {
            LastTextQuery = textQuery;

            return Task.FromResult<IReadOnlyList<RecommendationResponse>>(Places);
        }
    }
}