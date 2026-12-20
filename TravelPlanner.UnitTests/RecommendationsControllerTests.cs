using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Controllers;
using TravelPlanner.Enums;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class RecommendationsControllerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(null, 25.28, RecommendationCategory.Food)]
    [InlineData(54.68, null, RecommendationCategory.Food)]
    [InlineData(54.68, 25.28, null)]
    public async Task GetAsync_WhenAValueIsMissing_ReturnsBadRequest(
        double? latitude,
        double? longitude,
        RecommendationCategory? category)
    {
        var controller = new RecommendationsController(new RecommendationServiceStub());

        var result = await controller.GetAsync(latitude, longitude, category, Token);

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task GetAsync_WhenAllValuesAreGiven_ReturnsPlacesAndPassesTheValuesOn()
    {
        var places = new List<RecommendationResponse>
        {
            new("p1", "Cafe", "Street 1", 54.68, 25.28, 4.6, 120)
        };
        var service = new RecommendationServiceStub { Places = places };
        var controller = new RecommendationsController(service);

        var result = await controller.GetAsync(54.68, 25.28, RecommendationCategory.Accommodation, Token);

        Assert.Same(places, Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(54.68, service.LastLatitude);
        Assert.Equal(25.28, service.LastLongitude);
        Assert.Equal(RecommendationCategory.Accommodation, service.LastCategory);
    }

    [Fact]
    public async Task GetAsync_WhenServiceRejectsTheValues_ReturnsBadRequestWithTheMessage()
    {
        var service = new RecommendationServiceStub { Failure = new ArgumentException("Coordinates are out of range.") };
        var controller = new RecommendationsController(service);

        var result = await controller.GetAsync(95, 25.28, RecommendationCategory.Food, Token);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Contains("Coordinates are out of range.", Assert.IsType<BadRequestObjectResult>(result).Value!.ToString());
    }

    [Fact]
    public async Task SearchCitiesAsync_ReturnsTheSuggestionsFromTheService()
    {
        var suggestions = new List<PlaceSuggestionResponse> { new("p1", "Vilnius, Lithuania") };
        var service = new RecommendationServiceStub { Suggestions = suggestions };
        var controller = new RecommendationsController(service);

        var result = await controller.SearchCitiesAsync("vil", "session", Token);

        Assert.Same(suggestions, Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("vil", service.LastText);
    }

    [Fact]
    public async Task SearchCitiesAsync_AsksForCitiesOnly()
    {
        var service = new RecommendationServiceStub();
        var controller = new RecommendationsController(service);

        await controller.SearchCitiesAsync("vil", null, Token);

        Assert.Equal(true, service.LastCitiesOnly);
    }

    [Fact]
    public async Task SearchPlacesAsync_ReturnsTheSuggestionsAndAsksForAllPlaces()
    {
        var suggestions = new List<PlaceSuggestionResponse> { new("p1", "Gedimino pr. 1, Vilnius") };
        var service = new RecommendationServiceStub { Suggestions = suggestions };
        var controller = new RecommendationsController(service);

        var result = await controller.SearchPlacesAsync("gedim", "session", Token);

        Assert.Same(suggestions, Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(false, service.LastCitiesOnly);
    }

    [Fact]
    public async Task GetPlaceAsync_WhenFound_ReturnsTheLocation()
    {
        var location = new PlaceLocationResponse("p1", "Vilnius", 54.6872, 25.2797);
        var service = new RecommendationServiceStub { Location = location };
        var controller = new RecommendationsController(service);

        var result = await controller.GetPlaceAsync("p1", null, Token);

        Assert.Same(location, Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("p1", service.LastPlaceId);
    }

    [Fact]
    public async Task GetPlaceAsync_WhenServiceRejectsThePlaceId_ReturnsBadRequestWithTheMessage()
    {
        var service = new RecommendationServiceStub { Failure = new ArgumentException("Place id is required.") };
        var controller = new RecommendationsController(service);

        var result = await controller.GetPlaceAsync(" ", null, Token);

        Assert.Contains("Place id is required.", Assert.IsType<BadRequestObjectResult>(result).Value!.ToString());
    }

    private sealed class RecommendationServiceStub : IRecommendationService
    {
        public Exception? Failure { get; init; }
        public IReadOnlyList<PlaceSuggestionResponse> Suggestions { get; init; } = Array.Empty<PlaceSuggestionResponse>();
        public IReadOnlyList<RecommendationResponse> Places { get; init; } = Array.Empty<RecommendationResponse>();
        public PlaceLocationResponse Location { get; init; } = new("id", "Vilnius", 54.68, 25.28);

        public double LastLatitude { get; private set; }
        public double LastLongitude { get; private set; }
        public RecommendationCategory LastCategory { get; private set; }
        public string? LastText { get; private set; }
        public string? LastPlaceId { get; private set; }
        public bool? LastCitiesOnly { get; private set; }

        public Task<IReadOnlyList<PlaceSuggestionResponse>> SearchPlacesAsync(
            string? text,
            string? sessionToken,
            bool citiesOnly,
            CancellationToken cancellationToken)
        {
            LastText = text;
            LastCitiesOnly = citiesOnly;

            return Task.FromResult(Suggestions);
        }

        public Task<PlaceLocationResponse> GetPlaceLocationAsync(
            string placeId,
            string? sessionToken,
            CancellationToken cancellationToken,
            bool includeHours = false)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            LastPlaceId = placeId;

            return Task.FromResult(Location);
        }

        public Task<IReadOnlyList<RecommendationResponse>> GetRecommendationsAsync(
            double latitude,
            double longitude,
            RecommendationCategory category,
            CancellationToken cancellationToken)
        {
            if (Failure is not null)
            {
                throw Failure;
            }

            LastLatitude = latitude;
            LastLongitude = longitude;
            LastCategory = category;

            return Task.FromResult(Places);
        }
    }
}