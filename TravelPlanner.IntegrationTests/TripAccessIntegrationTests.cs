using System.Net;
using System.Net.Http.Json;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class TripAccessIntegrationTests
{
    private readonly ApiFactory _factory;

    public TripAccessIntegrationTests(ApiFactory factory) => _factory = factory;

    private static AddActivityRequest NewActivity() => new(
        Name: "Museum",
        Category: "Activities",
        Latitude: 54.6872,
        Longitude: 25.2797,
        DurationHours: 1);

    [Theory]
    [InlineData("/api/Trip/{0}")]
    [InlineData("/api/Plan/{0}")]
    [InlineData("/api/Plan/{0}/history")]
    [InlineData("/api/trips/{0}/activities/prioritized")]
    [InlineData("/api/trips/{0}/activities/selected")]
    public async Task Get_WithoutSigningIn_ReturnsUnauthorized(string template)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(string.Format(template, Guid.NewGuid()), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/Trip/{0}")]
    [InlineData("/api/Plan/{0}")]
    [InlineData("/api/Plan/{0}/history")]
    [InlineData("/api/trips/{0}/activities/prioritized")]
    [InlineData("/api/trips/{0}/activities/selected")]
    public async Task Get_ForASignedInUserWhoIsNotAMember_ReturnsNotFound(string template)
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.GetAsync(string.Format(template, trip.Id), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RestorePlan_WithoutSigningIn_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsync($"/api/Plan/{Guid.NewGuid()}/restore/1", null, ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RestorePlan_ForASignedInUserWhoIsNotAMember_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.PostAsync($"/api/Plan/{trip.Id}/restore/1", null, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AddActivity_WithoutSigningIn_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"/api/trips/{Guid.NewGuid()}/activities", NewActivity(), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
    [Fact]
    public async Task AddActivity_ForASignedInUserWhoIsNotAMember_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.PostAsJsonAsync(
            $"/api/trips/{trip.Id}/activities", NewActivity(), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/Budget/summary?tripCode={0}")]
    [InlineData("/api/Budget/settlement?tripCode={0}")]
    public async Task BudgetRead_WithoutSigningIn_ReturnsUnauthorized(string template)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(string.Format(template, "ANY"), ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/Budget/summary?tripCode={0}")]
    [InlineData("/api/Budget/settlement?tripCode={0}")]
    public async Task BudgetRead_ForASignedInUserWhoIsNotAMember_ReturnsNotFound(string template)
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.GetAsync(
            string.Format(template, Uri.EscapeDataString(trip.InviteCode)), ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetLimits_WithoutSigningIn_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/Budget/limits",
            new SetBudgetLimitsRequest { TripCode = "ANY", CategoryLimits = new() { ["Food"] = 10m } },
            ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SetLimits_ForASignedInUserWhoIsNotAMember_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.PostAsJsonAsync(
            "/api/Budget/limits",
            new SetBudgetLimitsRequest { TripCode = trip.InviteCode, CategoryLimits = new() { ["Food"] = 10m } },
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AddExpense_WithoutSigningIn_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/Budget/expense",
            new AddExpenseRequest { TripCode = "ANY", ParticipantId = Guid.NewGuid(), Category = "Food", Amount = 10m },
            ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AddExpense_ForASignedInUserWhoIsNotAMember_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.PostAsJsonAsync(
            "/api/Budget/expense",
            new AddExpenseRequest
            {
                TripCode = trip.InviteCode,
                ParticipantId = trip.OrganizerId,
                Category = "Food",
                Amount = 10m
            },
            ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}