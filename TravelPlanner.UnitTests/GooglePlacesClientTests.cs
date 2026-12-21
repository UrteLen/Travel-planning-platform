using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class GooglePlacesClientTests
{
    private readonly StubHandler _handler = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private GooglePlacesClient CreateClient(string? apiKey = "test-key")
    {
        var settings = new Dictionary<string, string?>();

        if (apiKey is not null)
        {
            settings["GooglePlaces:ApiKey"] = apiKey;
        }

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings)
            .Build();

        return new GooglePlacesClient(new HttpClient(_handler), configuration);
    }

    private static string PlaceWithPeriods(string periods) => $$"""
        {"id":"p1","displayName":{"text":"Park"},"location":{"latitude":54,"longitude":25},
         "regularOpeningHours":{"periods":{{periods}}}}
        """;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AutocompletePlacesAsync_ReturnsSuggestionsAndAppliesCityFilterOnlyWhenRequested(bool citiesOnly)
    {
        _handler.Json = """
            {"suggestions":[
              {"placePrediction":{"placeId":"p1","text":{"text":"Vilnius, Lithuania"}}},
              {"placePrediction":{"text":{"text":"No id"}}},
              {}
            ]}
            """;

        var result = await CreateClient().AutocompletePlacesAsync("vil", "session", citiesOnly, Token);

        var suggestion = Assert.Single(result);
        Assert.Equal("p1", suggestion.PlaceId);
        Assert.Equal("Vilnius, Lithuania", suggestion.Description);
        Assert.Equal(citiesOnly, _handler.Body!.Contains("(cities)"));
        Assert.Equal("test-key", _handler.ApiKey);
        Assert.Contains("\"input\":\"vil\"", _handler.Body);
    }

    [Fact]
    public async Task AutocompletePlacesAsync_WhenThereAreNoUsableSuggestions_ReturnsEmpty()
    {
        _handler.Json = """
            {"suggestions":[
              {"placePrediction":{"placeId":"p2"}},
              {"placePrediction":{"placeId":"p3","text":{}}}
            ]}
            """;

        Assert.Empty(await CreateClient().AutocompletePlacesAsync("vil", null, false, Token));

        _handler.Json = "{}";

        Assert.Empty(await CreateClient().AutocompletePlacesAsync("vil", null, false, Token));
    }

    [Fact]
    public async Task GetPlaceLocationAsync_ReturnsNameAndCoordinates()
    {
        _handler.Json = """
            {"id":"p1","displayName":{"text":"Vilnius"},"location":{"latitude":54.6872,"longitude":25.2797}}
            """;

        var result = await CreateClient().GetPlaceLocationAsync("p1", null, Token);

        Assert.Equal("p1", result.PlaceId);
        Assert.Equal("Vilnius", result.Name);
        Assert.Null(result.WeeklyHours);
        Assert.DoesNotContain("regularOpeningHours", _handler.FieldMask!);
        Assert.Equal(54.6872, result.Latitude);
        Assert.Equal(25.2797, result.Longitude);
    }

    [Fact]
    public async Task GetPlaceLocationAsync_SendsTheEscapedSessionTokenInTheQuery()
    {
        _handler.Json = """{"id":"p 1","displayName":{"text":"Vilnius"},"location":{"latitude":54,"longitude":25}}""";

        await CreateClient().GetPlaceLocationAsync("p 1", "tok en", Token);

        Assert.Equal("?sessionToken=tok%20en", _handler.Uri!.Query);
        Assert.EndsWith("places/p%201", _handler.Uri.AbsolutePath);
    }

    [Fact]
    public async Task GetPlaceLocationAsync_WhenGoogleReturns404_ThrowsPlaceNotFoundException()
    {
        _handler.Status = HttpStatusCode.NotFound;

        await Assert.ThrowsAsync<PlaceNotFoundException>(() =>
            CreateClient().GetPlaceLocationAsync("missing", null, Token));
    }

    [Theory]
    [InlineData("""{"displayName":{"text":"X"},"location":{"latitude":1,"longitude":2}}""")]
    [InlineData("""{"id":"p1","location":{"latitude":1,"longitude":2}}""")]
    [InlineData("""{"id":"p1","displayName":{},"location":{"latitude":1,"longitude":2}}""")]
    [InlineData("""{"id":"p1","displayName":{"text":"X"}}""")]
    public async Task GetPlaceLocationAsync_WhenGoogleReturnsAnIncompletePlace_ThrowsPlaceNotFoundException(string json)
    {
        _handler.Json = json;

        await Assert.ThrowsAsync<PlaceNotFoundException>(() =>
            CreateClient().GetPlaceLocationAsync("p1", null, Token));
    }

    [Fact]
    public async Task SearchPlacesAsync_MapsPlacesAndSkipsIncompleteOnes()
    {
        _handler.Json = """
            {"places":[
              {"id":"a","displayName":{"text":"Cafe"},"formattedAddress":"Street 1",
               "location":{"latitude":54.7,"longitude":25.3},"rating":4.6,"userRatingCount":120},
              {"id":"b","displayName":{"text":"No location"}}
            ]}
            """;

        var result = await CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token);

        var place = Assert.Single(result);
        Assert.Equal("Cafe", place.Name);
        Assert.Equal("Street 1", place.Address);
        Assert.Equal(4.6, place.Rating);
        Assert.Equal(120, place.RatingCount);
        Assert.Contains("\"textQuery\":\"hotels\"", _handler.Body);
        Assert.Contains("places.rating", _handler.FieldMask);
    }

    [Fact]
    public async Task SearchPlacesAsync_FollowsNextPageTokenAndJoinsAllPages()
    {
        _handler.Pages.Enqueue("""{"places":[{"id":"a","displayName":{"text":"First"},"location":{"latitude":1,"longitude":2}}],"nextPageToken":"t2"}""");
        _handler.Pages.Enqueue("""{"places":[{"id":"b","displayName":{"text":"Second"},"location":{"latitude":1,"longitude":2}}]}""");

        var result = await CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token);

        Assert.Equal(new[] { "First", "Second" }, result.Select(place => place.Name));
        Assert.Equal(2, _handler.Calls);
        Assert.Contains("\"pageToken\":\"t2\"", _handler.Body);
    }

    [Fact]
    public async Task SearchPlacesAsync_StopsAfterTwoPagesAndRemovesDuplicates()
    {
        _handler.Json = """{"places":[{"id":"a","displayName":{"text":"Same"},"location":{"latitude":1,"longitude":2}}],"nextPageToken":"again"}""";

        var result = await CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token);

        Assert.Single(result);
        Assert.Equal(2, _handler.Calls);
    }

    [Fact]
    public async Task SearchPlacesAsync_WhenGoogleReturnsNoPlaces_ReturnsEmptyList()
    {
        _handler.Json = "{}";

        var result = await CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token);

        Assert.Empty(result);
    }

    [Fact]
    public async Task AnyCall_WhenApiKeyIsMissing_ThrowsPlacesNotConfiguredExceptionAndSendsNothing()
    {
        await Assert.ThrowsAsync<PlacesNotConfiguredException>(() =>
            CreateClient(apiKey: null).AutocompletePlacesAsync("vil", null, citiesOnly: true, Token));

        Assert.Equal(0, _handler.Calls);
    }

    [Fact]
    public async Task AnyCall_WhenGoogleReturnsServerError_ThrowsPlacesProviderException()
    {
        _handler.Status = HttpStatusCode.InternalServerError;

        await Assert.ThrowsAsync<PlacesProviderException>(() =>
            CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token));
    }

    [Fact]
    public async Task AnyCall_WhenNetworkFails_ThrowsPlacesProviderException()
    {
        _handler.ThrowOnSend = new HttpRequestException("no network");

        await Assert.ThrowsAsync<PlacesProviderException>(() =>
            CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token));
    }

    [Fact]
    public async Task AnyCall_WhenGoogleReturnsAnEmptyBody_ThrowsPlacesProviderException()
    {
        _handler.Json = "null";

        var ex = await Assert.ThrowsAsync<PlacesProviderException>(() =>
            CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token));

        Assert.Contains("empty answer", ex.Message);
    }

    [Fact]
    public async Task AnyCall_WhenGoogleTimesOut_ThrowsPlacesProviderException()
    {
        _handler.ThrowOnSend = new TaskCanceledException("timeout");

        var ex = await Assert.ThrowsAsync<PlacesProviderException>(() =>
            CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, Token));

        Assert.Contains("did not answer in time", ex.Message);
    }

    [Fact]
    public async Task AnyCall_WhenTheCallerCancels_DoesNotReportAProviderError()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        _handler.ThrowOnSend = new TaskCanceledException();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateClient().SearchPlacesAsync("hotels", 54.68, 25.28, 10_000, cts.Token));
    }

    [Fact]
    public async Task GetPlaceLocationAsync_EmptyPeriodsMeanClosedAllWeek()
    {
        _handler.Json = """
            {"id":"p1","displayName":{"text":"Cafe"},"location":{"latitude":54,"longitude":25},"regularOpeningHours":{"periods":[]}}
            """;

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        Assert.Empty(Assert.IsType<OpeningPeriod[]>(place.WeeklyHours));
    }

    [Fact]
    public async Task GetPlaceLocationAsync_MissingPeriodsMeanUnknownHours()
    {
        _handler.Json = """
            {"id":"p1","displayName":{"text":"Cafe"},"location":{"latitude":54,"longitude":25},"regularOpeningHours":{}}
            """;

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        Assert.Null(place.WeeklyHours);
    }

    [Fact]
    public async Task GetPlaceLocationAsync_WhenThereIsNoOpeningHoursObject_ReturnsNullHours()
    {
        _handler.Json = """{"id":"p1","displayName":{"text":"Park"},"location":{"latitude":54,"longitude":25}}""";

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        Assert.Null(place.WeeklyHours);
    }

    [Fact]
    public async Task GetPlaceLocationAsync_SplitsSaturdayNightAcrossTheWeekBoundary()
    {
        _handler.Json = """
            {"id":"p1","displayName":{"text":"Cafe"},"location":{"latitude":54,"longitude":25},
             "regularOpeningHours":{"periods":[{"open":{"day":6,"hour":22,"minute":30},"close":{"day":0,"hour":2}}]}}
            """;

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        Assert.Contains("regularOpeningHours", _handler.FieldMask!);
        var hours = new WeeklyHours(Assert.IsType<OpeningPeriod[]>(place.WeeklyHours));
        var saturday = new DateTime(2026, 12, 19, 23, 0, 0);
        Assert.True(hours.CanVisit(saturday, TimeSpan.FromHours(3)));
        Assert.False(hours.CanVisit(saturday, TimeSpan.FromMinutes(181)));
        Assert.False(hours.CanVisit(saturday.AddDays(1), TimeSpan.FromHours(1)));
    }

    [Fact]
    public async Task GetPlaceLocationAsync_RecognizesAlwaysOpenWithoutClosingTime()
    {
        _handler.Json = """
            {"id":"p1","displayName":{"text":"Park"},"location":{"latitude":54,"longitude":25},
             "regularOpeningHours":{"periods":[{"open":{"day":0,"hour":0,"minute":0}}]}}
            """;

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        var hours = new WeeklyHours(Assert.IsType<OpeningPeriod[]>(place.WeeklyHours));
        Assert.True(hours.CanVisit(new DateTime(2026, 12, 19), TimeSpan.FromDays(8)));
    }

    [Theory]
    [InlineData("""[{"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":7,"hour":9,"minute":0},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":-1,"hour":9,"minute":0},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":24,"minute":0},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":-1,"minute":0},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":9,"minute":60},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":9,"minute":-1},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":9,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":0,"hour":0,"minute":0}},{"open":{"day":1,"hour":9,"minute":0},"close":{"day":1,"hour":18,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":9,"minute":0},"close":{"day":1,"hour":25,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":9,"minute":0},"close":{"day":1,"hour":9,"minute":0}}]""")]
    [InlineData("""[{"open":{"day":1,"hour":10,"minute":0},"close":{"day":1,"hour":9,"minute":0}}]""")]
    public async Task GetPlaceLocationAsync_WhenThePeriodsAreInvalid_ReturnsNullHours(string periods)
    {
        _handler.Json = PlaceWithPeriods(periods);

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        Assert.Null(place.WeeklyHours);
    }

    [Fact]
    public async Task GetPlaceLocationAsync_WhenAPeriodEndsExactlyAtMidnight_DoesNotAddAnEmptyNextDay()
    {
        _handler.Json = PlaceWithPeriods("""[{"open":{"day":1,"hour":10,"minute":0},"close":{"day":2,"hour":0,"minute":0}}]""");

        var place = await CreateClient().GetPlaceLocationAsync("p1", null, Token, includeHours: true);

        var period = Assert.Single(place.WeeklyHours!);
        Assert.Equal(1, period.Day);
        Assert.Equal(600, period.StartMinute);
        Assert.Equal(1440, period.EndMinute);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;
        public string Json { get; set; } = "{}";
        public Queue<string> Pages { get; } = new();
        public Exception? ThrowOnSend { get; set; }
        public int Calls { get; private set; }
        public string? Body { get; private set; }
        public string? ApiKey { get; private set; }
        public string? FieldMask { get; private set; }
        public Uri? Uri { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Uri = request.RequestUri;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            ApiKey = request.Headers.TryGetValues("X-Goog-Api-Key", out var key) ? key.FirstOrDefault() : null;
            FieldMask = request.Headers.TryGetValues("X-Goog-FieldMask", out var mask) ? mask.FirstOrDefault() : null;

            if (ThrowOnSend is not null)
            {
                throw ThrowOnSend;
            }

            var json = Pages.Count > 0 ? Pages.Dequeue() : Json;

            return new HttpResponseMessage(Status)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
        }
    }
}