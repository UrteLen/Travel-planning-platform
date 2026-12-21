using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Service;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class PlanIntegrationTests
{
    private const double VilniusLatitude = 54.6872;
    private const double VilniusLongitude = 25.2797;

    private readonly ApiFactory _factory;

    public PlanIntegrationTests(ApiFactory factory) => _factory = factory;

    private static GeneratePlanRequest Request(double latitude = VilniusLatitude, string changedBy = "Urte") =>
        new(latitude, VilniusLongitude, DateTime.Today.AddDays(3).AddHours(9), ScheduleTravelMode.Walk, changedBy);

    private WebApplicationFactory<Program> WithRoutes() =>
        _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<ITravelTimeEstimator, StraightLineTravelTimeEstimator>()));

    private static async Task<TestTrip> CreateTripWithActivitiesAsync(HttpClient client, CancellationToken ct)
    {
        var trip = await client.CreateTripAsync(ct);
        await client.AddActivityAsync(trip.Id, "Gediminas Tower", 54.6869, 25.2908, ct);
        await client.AddActivityAsync(trip.Id, "Cathedral", 54.6857, 25.2879, ct);
        return trip;
    }

    private static async Task<string> ErrorOf(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        return body.GetProperty("error").GetString()!;
    }

    [Fact]
    public async Task Generate_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.PostAsJsonAsync($"/api/Plan/{Guid.NewGuid()}/generate", Request(), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Trip not found", await ErrorOf(response, ct));
    }

    [Theory]
    [InlineData(99)]
    [InlineData(-5)]
    public async Task Generate_WithInvalidTravelMode_ReturnsBadRequest(int mode)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await client.PostAsJsonAsync(
            $"/api/Plan/{trip.Id}/generate", Request() with { TravelMode = (ScheduleTravelMode)mode }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty(nameof(GeneratePlanRequest.TravelMode)).EnumerateArray());
    }

    [Fact]
    public async Task Generate_WithInvalidStartCoordinates_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await client.PostAsJsonAsync(
            $"/api/Plan/{trip.Id}/generate", Request(latitude: 95), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.NotEmpty(problem.GetProperty("errors").GetProperty(nameof(GeneratePlanRequest.StartLatitude)).EnumerateArray());
    }

    [Fact]
    public async Task Generate_WithoutTravelMode_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        var request = Request();
        using var response = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate",
            new { request.StartLatitude, request.StartLongitude, request.StartTime, request.ChangedBy }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Contains("travelMode", problem.GetProperty("errors").GetProperty("$")[0].GetString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Generate_RequiresTripMembership()
    {
        var ct = TestContext.Current.CancellationToken;
        using var member = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await CreateTripWithActivitiesAsync(member, ct);
        var url = $"/api/Plan/{trip.Id}/generate";
        using var anonymous = _factory.CreateClient();
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var unauthenticated = await anonymous.PostAsJsonAsync(url, Request(), ct);
        using var forbidden = await outsider.PostAsJsonAsync(url, Request(), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthenticated.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
    }

    [Theory]
    [InlineData(-1, 23, 59)]
    [InlineData(2, 0, 0)]
    public async Task Generate_OutsideTripDates_ReturnsBadRequest(int day, int hour, int minute)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        var start = Request().StartTime.Date.AddDays(day).AddHours(hour).AddMinutes(minute);

        using var response = await client.PostAsJsonAsync(
            $"/api/Plan/{trip.Id}/generate", Request() with { StartTime = start }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The route must start within the trip dates.", await ErrorOf(response, ct));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 23)]
    public async Task Generate_OnFirstOrLastDay_AcceptsOneHourVisit(int day, int hour)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        await client.AddActivityAsync(trip.Id, "Museum", VilniusLatitude, VilniusLongitude, ct);
        var start = Request().StartTime.Date.AddDays(day).AddHours(hour);

        using var response = await client.PostAsJsonAsync(
            $"/api/Plan/{trip.Id}/generate", Request() with { StartTime = start }, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement[]>(ct))!);
    }

    [Fact]
    public async Task Generate_WhenLastVisitEndsAfterTrip_ReturnsBadRequestAndPreservesPlanAndHistory()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        await client.AddActivityAsync(trip.Id, "Museum", VilniusLatitude, VilniusLongitude, ct);
        var url = $"/api/Plan/{trip.Id}";
        using var generated = await client.PostAsJsonAsync($"{url}/generate", Request(), ct);
        generated.EnsureSuccessStatusCode();
        var plan = await client.GetStringAsync(url, ct);
        var history = await client.GetStringAsync($"{url}/history", ct);
        var start = Request().StartTime.Date.AddDays(1).AddHours(23).AddMinutes(1);

        using var response = await client.PostAsJsonAsync(
            $"{url}/generate", Request() with { StartTime = start }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The route ends after the trip. Choose an earlier start time.", await ErrorOf(response, ct));
        Assert.Equal(plan, await client.GetStringAsync(url, ct));
        Assert.Equal(history, await client.GetStringAsync($"{url}/history", ct));
    }

    [Fact]
    public async Task Generate_WhenActivityAddedDuringLookup_RejectsOutdatedPlan()
    {
        var ct = TestContext.Current.CancellationToken;
        using var member = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await member.CreateTripAsync(ct);
        await member.AddActivityAsync(trip.Id, "Museum", 54.68, 25.29, ct);
        await using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<ITravelTimeEstimator>(new ActivityAddingEstimator(member, trip.Id))));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = member.DefaultRequestHeaders.Authorization;

        using var response = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate", Request(), ct);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty((await member.GetFromJsonAsync<JsonElement[]>($"/api/Plan/{trip.Id}", ct))!);
    }

    [Fact]
    public async Task Generate_WhenRoutesUnavailable_PreservesPreviousPlanAndHistory()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = WithRoutes();
        using var client = await factory.CreateLoggedInClientAsync(ct);
        var trip = await CreateTripWithActivitiesAsync(client, ct);
        var url = $"/api/Plan/{trip.Id}";
        using var generated = await client.PostAsJsonAsync($"{url}/generate", Request(), ct);
        generated.EnsureSuccessStatusCode();
        var plan = await client.GetStringAsync(url, ct);
        var history = await client.GetStringAsync($"{url}/history", ct);

        using var offline = _factory.CreateClient();
        offline.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        using var failed = await offline.PostAsJsonAsync($"{url}/generate", Request(), ct);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Equal(plan, await client.GetStringAsync(url, ct));
        Assert.Equal(history, await client.GetStringAsync($"{url}/history", ct));
    }

    [Fact]
    public async Task Generate_WithActivities_ReturnsVisitsAndTheyCanBeFetchedAgain()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = WithRoutes();
        using var client = await factory.CreateLoggedInClientAsync(ct);
        var trip = await CreateTripWithActivitiesAsync(client, ct);

        var generated = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate", Request(), ct);
        generated.EnsureSuccessStatusCode();
        var visits = await generated.Content.ReadFromJsonAsync<JsonElement[]>(ct);

        Assert.NotNull(visits);
        Assert.NotEmpty(visits);

        var stored = await client.GetFromJsonAsync<JsonElement[]>($"/api/Plan/{trip.Id}", ct);
        Assert.NotNull(stored);
        Assert.Equal(visits.Length, stored.Length);
    }

    [Fact]
    public async Task Get_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.GetAsync($"/api/Plan/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task History_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.GetAsync($"/api/Plan/{Guid.NewGuid()}/history", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task History_AfterGeneratingAPlan_RecordsWhoChangedIt()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = WithRoutes();
        using var client = await factory.CreateLoggedInClientAsync(ct);
        var trip = await CreateTripWithActivitiesAsync(client, ct);
        (await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate", Request(changedBy: "Urte"), ct))
            .EnsureSuccessStatusCode();

        var history = await client.GetFromJsonAsync<JsonElement[]>($"/api/Plan/{trip.Id}/history", ct);

        Assert.NotNull(history);
        Assert.Contains(history, version => version.GetProperty("changedBy").GetString() == "Urte");
    }

    [Fact]
    public async Task Restore_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.PostAsync($"/api/Plan/{Guid.NewGuid()}/restore/1", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Restore_ForUnknownVersion_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await client.PostAsync($"/api/Plan/{trip.Id}/restore/999", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Version not found", await ErrorOf(response, ct));
    }

    [Fact]
    public async Task Restore_ExistingVersion_CreatesANewVersionThatPointsBack()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = WithRoutes();
        using var client = await factory.CreateLoggedInClientAsync(ct);
        var trip = await CreateTripWithActivitiesAsync(client, ct);
        (await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate", Request(), ct)).EnsureSuccessStatusCode();
        var history = await client.GetFromJsonAsync<JsonElement[]>($"/api/Plan/{trip.Id}/history", ct);
        Assert.NotNull(history);
        var target = history.Min(version => version.GetProperty("versionNumber").GetInt32());

        using var response = await client.PostAsync($"/api/Plan/{trip.Id}/restore/{target}?changedBy=Urte", null, ct);

        response.EnsureSuccessStatusCode();
        var restored = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(target, restored.GetProperty("restoredFromVersion").GetInt32());
        Assert.True(restored.GetProperty("versionNumber").GetInt32() > target);
        Assert.Equal("Urte", restored.GetProperty("changedBy").GetString());
    }

    private sealed class ActivityAddingEstimator(HttpClient member, Guid tripId) : ITravelTimeEstimator
    {
        public async Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination,
            ScheduleTravelMode travelMode, DateTime departureTime, TimeZoneInfo? timeZone = null,
            CancellationToken cancellationToken = default)
        {
            await member.AddActivityAsync(tripId, "Park", 54.69, 25.28, cancellationToken);
            return TimeSpan.FromMinutes(10);
        }
    }
}
