using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class PlanIntegrationTests
{
    private const double VilniusLatitude = 54.6872;
    private const double VilniusLongitude = 25.2797;

    private readonly ApiFactory _factory;

    public PlanIntegrationTests(ApiFactory factory) => _factory = factory;

    private static GeneratePlanRequest Request(double speed = 30, double latitude = VilniusLatitude, string changedBy = "Urte") =>
        new(latitude, VilniusLongitude, DateTime.Today.AddDays(3).AddHours(9), speed, changedBy);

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
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync($"/api/Plan/{Guid.NewGuid()}/generate", Request(), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Trip not found", await ErrorOf(response, ct));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Generate_WithNonPositiveSpeed_ReturnsBadRequest(double speed)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate", Request(speed), ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Speed must be positive", await ErrorOf(response, ct));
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
        Assert.Equal("Invalid start coordinates", await ErrorOf(response, ct));
    }

    [Fact]
    public async Task Generate_WithActivities_ReturnsVisitsAndTheyCanBeFetchedAgain()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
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
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync($"/api/Plan/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task History_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync($"/api/Plan/{Guid.NewGuid()}/history", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task History_AfterGeneratingAPlan_RecordsWhoChangedIt()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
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
        using var client = _factory.CreateClient();

        using var response = await client.PostAsync($"/api/Plan/{Guid.NewGuid()}/restore/1", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Trip not found", await ErrorOf(response, ct));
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
        using var client = await _factory.CreateLoggedInClientAsync(ct);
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
}