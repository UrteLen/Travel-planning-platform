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

        var result = await _service.GetRecommendationsAsync(54.68, 25.28, RecommendationCategory.Food, Token);

        Assert.Equal(new[] { "B", "D", "A", "C" }, result.Select(place => place.Name));
    }

    [Fact]
    public async Task GetRecommendationsAsync_SearchesWithTheTextOfTheCategory()
    {
        await _service.GetRecommendationsAsync(54.68, 25.28, RecommendationCategory.Accommodation, Token);

        Assert.Equal("hotels", _client.LastTextQuery);
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenCoordinatesAreOutOfRange_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(95, 25.28, RecommendationCategory.Food, Token));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(54.68, 200, RecommendationCategory.Food, Token));
    }

    [Fact]
    public async Task GetRecommendationsAsync_WhenCategoryIsUnknown_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetRecommendationsAsync(54.68, 25.28, (RecommendationCategory)99, Token));
    }

    [Fact]
    public async Task SearchPlacesAsync_WhenInputIsTooShort_ReturnsEmptyWithoutCallingGoogle()
    {
        var result = await _service.SearchPlacesAsync(" v ", null, citiesOnly: true, Token);

        Assert.Empty(result);
        Assert.Equal(0, _client.AutocompleteCalls);
    }

    [Fact]
    public async Task SearchPlacesAsync_TrimsInputBeforeCallingGoogle()
    {
        _client.Suggestions.Add(new PlaceSuggestionResponse("id-1", "Vilnius, Lithuania"));

        var result = await _service.SearchPlacesAsync("  vil  ", "session", citiesOnly: true, Token);

        Assert.Single(result);
        Assert.Equal("vil", _client.LastAutocompleteInput);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SearchPlacesAsync_PassesCitiesOnlyOnToGoogle(bool citiesOnly)
    {
        await _service.SearchPlacesAsync("vil", null, citiesOnly, Token);

        Assert.Equal(citiesOnly, _client.LastCitiesOnly);
    }

    [Fact]
    public async Task GetPlaceLocationAsync_WhenPlaceIdIsEmpty_ThrowsArgumentException()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetPlaceLocationAsync("  ", null, Token));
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

    private sealed class FakePlacesClient : IGooglePlacesClient
    {
        public List<PlaceSuggestionResponse> Suggestions { get; } = new();
        public List<RecommendationResponse> Places { get; } = new();
        public int AutocompleteCalls { get; private set; }
        public string? LastAutocompleteInput { get; private set; }
        public string? LastTextQuery { get; private set; }
        public bool? LastCitiesOnly { get; private set; }

        public Task<IReadOnlyList<PlaceSuggestionResponse>> AutocompletePlacesAsync(
            string input,
            string? sessionToken,
            bool citiesOnly,
            CancellationToken cancellationToken)
        {
            AutocompleteCalls++;
            LastAutocompleteInput = input;
            LastCitiesOnly = citiesOnly;

            return Task.FromResult<IReadOnlyList<PlaceSuggestionResponse>>(Suggestions);
        }

        public Task<PlaceLocationResponse> GetPlaceLocationAsync(
            string placeId,
            string? sessionToken,
            CancellationToken cancellationToken,
            bool includeHours = false)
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