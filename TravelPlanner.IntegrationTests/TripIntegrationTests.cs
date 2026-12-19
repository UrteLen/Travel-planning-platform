using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class TripIntegrationTests
{
    private readonly ApiFactory _factory;

    public TripIntegrationTests(ApiFactory factory) => _factory = factory;

    private static CreateTripRequest ValidTrip(string name = "Weekend in Rome")
    {
        var start = DateTime.Today.AddDays(5);
        return new CreateTripRequest(name, "Rome", start, start.AddDays(2), "Alice");
    }

    private static async Task<JsonElement> CreateTripAsync(
        HttpClient client, CreateTripRequest request, CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync("/api/Trip/create", request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    private static int ParticipantCount(JsonElement trip) =>
        trip.GetProperty("participants").EnumerateObject().Count();

    [Fact]
    public async Task Create_WithoutToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/Trip/create", ValidTrip(), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithValidRequest_ReturnsTripWithOrganizerAndInviteCode()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        var trip = await CreateTripAsync(client, ValidTrip(), ct);

        Assert.Equal("Weekend in Rome", trip.GetProperty("name").GetString());
        Assert.False(string.IsNullOrWhiteSpace(trip.GetProperty("inviteCode").GetString()));
        Assert.Equal(1, ParticipantCount(trip));
        var organizer = trip.GetProperty("participants").EnumerateObject().Single().Value;
        Assert.Equal("Organizer", organizer.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Create_WithCoordinates_StoresThem()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var request = ValidTrip() with { DestinationLatitude = 41.9, DestinationLongitude = 12.5 };

        var trip = await CreateTripAsync(client, request, ct);

        Assert.Equal(41.9, trip.GetProperty("destinationLatitude").GetDouble());
        Assert.Equal(12.5, trip.GetProperty("destinationLongitude").GetDouble());
    }

    [Theory]
    [InlineData("", "Rome", "Alice")]
    [InlineData("Trip", " ", "Alice")]
    [InlineData("Trip", "Rome", "")]
    public async Task Create_WithMissingText_ReturnsBadRequest(string name, string destination, string organizer)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var start = DateTime.Today.AddDays(5);

        using var response = await client.PostAsJsonAsync(
            "/api/Trip/create",
            new CreateTripRequest(name, destination, start, start.AddDays(1), organizer),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Name, destination and organizer name are required", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Create_WhenEndIsBeforeStart_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var start = DateTime.Today.AddDays(5);

        using var response = await client.PostAsJsonAsync(
            "/api/Trip/create",
            new CreateTripRequest("Trip", "Rome", start, start.AddDays(-1), "Alice"),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("End date cannot be earlier than start date", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Create_WhenStartIsInThePast_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var start = DateTime.Today.AddDays(-3);

        using var response = await client.PostAsJsonAsync(
            "/api/Trip/create",
            new CreateTripRequest("Trip", "Rome", start, start.AddDays(5), "Alice"),
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Start date cannot be in the past", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Create_WithOnlyLatitude_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.PostAsJsonAsync(
            "/api/Trip/create",
            ValidTrip() with { DestinationLatitude = 41.9 },
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Provide both destination latitude and longitude, or neither", body.GetProperty("error").GetString());
    }

    [Theory]
    [InlineData(95, 10)]
    [InlineData(-95, 10)]
    [InlineData(10, 190)]
    [InlineData(10, -190)]
    public async Task Create_WithCoordinatesOutOfRange_ReturnsBadRequest(double latitude, double longitude)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.PostAsJsonAsync(
            "/api/Trip/create",
            ValidTrip() with { DestinationLatitude = latitude, DestinationLongitude = longitude },
            ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Destination coordinates are out of range", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Get_ExistingTrip_ReturnsIt()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var created = await CreateTripAsync(client, ValidTrip("Lookup trip"), ct);
        var id = created.GetProperty("id").GetGuid();

        var found = await client.GetFromJsonAsync<JsonElement>($"/api/Trip/{id}", ct);

        Assert.Equal("Lookup trip", found.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Get_UnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync($"/api/Trip/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal("Trip not found", body.GetProperty("error").GetString());
    }

    [Fact]
    public async Task Join_WithUnknownInviteCode_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/Trip/join", new JoinTripRequest("NOPE0000", "Bob"), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Join_AsGuest_AddsAParticipant()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var created = await CreateTripAsync(organizer, ValidTrip(), ct);
        var code = created.GetProperty("inviteCode").GetString()!;
        using var guest = _factory.CreateClient();

        using var response = await guest.PostAsJsonAsync("/api/Trip/join", new JoinTripRequest(code, "Bob"), ct);

        response.EnsureSuccessStatusCode();
        var joined = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(2, ParticipantCount(joined));
    }

    [Fact]
    public async Task Join_LinkedToAccountWithoutToken_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var created = await CreateTripAsync(organizer, ValidTrip(), ct);
        var code = created.GetProperty("inviteCode").GetString()!;
        using var anonymous = _factory.CreateClient();

        using var response = await anonymous.PostAsJsonAsync(
            "/api/Trip/join", new JoinTripRequest(code, "Bob", LinkToAccount: true), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Join_LinkedToAccountTwice_DoesNotAddAnotherParticipant()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var created = await CreateTripAsync(organizer, ValidTrip(), ct);
        var code = created.GetProperty("inviteCode").GetString()!;
        using var member = await _factory.CreateLoggedInClientAsync(ct, "Member");

        using var first = await member.PostAsJsonAsync(
            "/api/Trip/join", new JoinTripRequest(code, "Member", LinkToAccount: true), ct);
        using var second = await member.PostAsJsonAsync(
            "/api/Trip/join", new JoinTripRequest(code, "Member", LinkToAccount: true), ct);

        first.EnsureSuccessStatusCode();
        second.EnsureSuccessStatusCode();
        var trip = await second.Content.ReadFromJsonAsync<JsonElement>(ct);
        Assert.Equal(2, ParticipantCount(trip));
    }
}