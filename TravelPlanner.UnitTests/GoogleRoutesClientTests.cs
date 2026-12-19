using TravelPlanner.Enums;
using System.Net;
using System.Text;
using System.Text.Json;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class GoogleRoutesClientTests
{
    [Theory]
    [InlineData(ScheduleTravelMode.Walk, "WALK")]
    [InlineData(ScheduleTravelMode.Drive, "DRIVE")]
    [InlineData(ScheduleTravelMode.Transit, "TRANSIT")]
    public async Task GetDurationAsync_SendsCoordinatesAndReadsFractionalSeconds(
        ScheduleTravelMode mode,
        string expectedGoogleMode)
    {
        var origin = new GeoLocation(54.6872, 25.2797);
        var destination = new GeoLocation(54.7, 25.3);
        using var httpClient = new HttpClient(new RoutesHandler(async (request, cancellationToken) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://routes.googleapis.com/directions/v2:computeRoutes", request.RequestUri?.AbsoluteUri);
            Assert.Equal("test-key", Assert.Single(request.Headers.GetValues("X-Goog-Api-Key")));
            Assert.Equal("routes.duration", Assert.Single(request.Headers.GetValues("X-Goog-FieldMask")));

            Assert.NotNull(request.Content);
            using var json = JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
            Assert.Equal(expectedGoogleMode, json.RootElement.GetProperty("travelMode").GetString());
            if (mode == ScheduleTravelMode.Transit)
            {
                Assert.Equal(new DateTimeOffset(2026, 12, 17, 10, 0, 0, TimeSpan.Zero),
                    json.RootElement.GetProperty("departureTime").GetDateTimeOffset());
            }
            else
            {
                Assert.False(json.RootElement.TryGetProperty("departureTime", out _));
            }

            AssertCoordinates(json.RootElement.GetProperty("origin"), origin);
            AssertCoordinates(json.RootElement.GetProperty("destination"), destination);

            return CreateResponse("""{"routes":[{"duration":"90.5s"}]}""");
        }));
        var client = new GoogleRoutesClient(httpClient, "test-key");

        var duration = await client.GetDurationAsync(origin, destination, mode, new DateTime(2026, 12, 17, 12, 0, 0), TestContext.Current.CancellationToken,
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Helsinki"));

        Assert.Equal(TimeSpan.FromSeconds(90.5), duration);
    }

    [Theory]
    [InlineData("""{"routes":[]}""")]
    [InlineData("""{"routes":[{"duration":"unknown"}]}""")]
    public async Task GetDurationAsync_WhenDurationIsUnavailable_Throws(string responseBody)
    {
        using var httpClient = new HttpClient(new RoutesHandler(
            (_, _) => Task.FromResult(CreateResponse(responseBody))));
        var client = new GoogleRoutesClient(httpClient, "test-key");

        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetDurationAsync(
            new GeoLocation(54.6872, 25.2797),
            new GeoLocation(54.7, 25.3),
            ScheduleTravelMode.Walk,
            new DateTime(2026, 12, 17),
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EstimateAsync_WhenGoogleRejectsRequest_ReportsUnavailableTravelTime()
    {
        using var httpClient = new HttpClient(new RoutesHandler(
            (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden))));
        ITravelTimeEstimator estimator = new GoogleRoutesClient(httpClient, "test-key");

        await Assert.ThrowsAsync<TravelTimeUnavailableException>(() => estimator.EstimateAsync(
            new GeoLocation(54.6872, 25.2797),
            new GeoLocation(54.7, 25.3),
            ScheduleTravelMode.Drive,
            new DateTime(2026, 12, 17),
            cancellationToken: TestContext.Current.CancellationToken));
    }

    private static void AssertCoordinates(JsonElement waypoint, GeoLocation expected)
    {
        var coordinates = waypoint.GetProperty("location").GetProperty("latLng");
        Assert.Equal(expected.Latitude, coordinates.GetProperty("latitude").GetDouble());
        Assert.Equal(expected.Longitude, coordinates.GetProperty("longitude").GetDouble());
    }

    private static HttpResponseMessage CreateResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
    }

    private sealed class RoutesHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _send;

        public RoutesHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
        {
            _send = send;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return _send(request, cancellationToken);
        }
    }
}
