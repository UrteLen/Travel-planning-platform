using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class BudgetEndpointTests
{
    private readonly ApiFactory _factory;

    public BudgetEndpointTests(ApiFactory factory) => _factory = factory;

    private static async Task<HttpResponseMessage> SetLimitsAsync(
        HttpClient client, string code, Dictionary<string, decimal> limits, CancellationToken ct) =>
        await client.PostAsJsonAsync(
            "/api/Budget/limits", new SetBudgetLimitsRequest { TripCode = code, CategoryLimits = limits }, ct);

    private static async Task<HttpResponseMessage> AddExpenseAsync(
        HttpClient client, string code, Guid participantId, string category, decimal amount, CancellationToken ct) =>
        await client.PostAsJsonAsync(
            "/api/Budget/expense",
            new AddExpenseRequest { TripCode = code, ParticipantId = participantId, Category = category, Amount = amount },
            ct);

    private static async Task<string> ErrorOf(HttpResponseMessage response, CancellationToken ct)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        return body.GetProperty("error").GetString()!;
    }

    [Fact]
    public async Task SetLimits_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await SetLimitsAsync(client, "NOPE0000", new() { ["Food"] = 10m }, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SetLimits_WithUnknownCategory_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await SetLimitsAsync(client, trip.InviteCode, new() { ["Banana"] = 10m }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Unknown category: Banana", await ErrorOf(response, ct));
    }

    [Fact]
    public async Task SetLimits_WithNegativeLimit_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await SetLimitsAsync(client, trip.InviteCode, new() { ["Food"] = -1m }, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Limit for Food cannot be negative", await ErrorOf(response, ct));
    }

    [Fact]
    public async Task SetLimits_WithValidLimits_AreVisibleInTheSummary()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await SetLimitsAsync(client, trip.InviteCode, new() { ["Food"] = 120m }, ct);
        response.EnsureSuccessStatusCode();

        var summary = await client.GetFromJsonAsync<JsonElement>(
            $"/api/Budget/summary?tripCode={Uri.EscapeDataString(trip.InviteCode)}", ct);
        var food = summary.GetProperty("results").EnumerateArray()
            .Single(result => result.GetProperty("category").GetString() == "Food");
        Assert.Equal(120m, food.GetProperty("limit").GetDecimal());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task AddExpense_WithNonPositiveAmount_ReturnsBadRequest(int amount)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await AddExpenseAsync(client, trip.InviteCode, trip.OrganizerId, "Food", amount, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Amount must be greater than 0", await ErrorOf(response, ct));
    }

    [Fact]
    public async Task AddExpense_WithInvalidCategory_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await AddExpenseAsync(client, trip.InviteCode, trip.OrganizerId, "Banana", 10m, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Invalid category", await ErrorOf(response, ct));
    }

    [Fact]
    public async Task AddExpense_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await AddExpenseAsync(client, "NOPE0000", Guid.NewGuid(), "Food", 10m, ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AddExpense_ForUnknownParticipant_ReturnsBadRequest()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await AddExpenseAsync(client, trip.InviteCode, Guid.NewGuid(), "Food", 10m, ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Participant not found", await ErrorOf(response, ct));
    }

    [Theory]
    [InlineData(50, "Ok")]
    [InlineData(90, "Warning")]
    [InlineData(101, "Exceeded")]
    public async Task Summary_ReportsStatusByHowMuchOfTheLimitIsSpent(int spent, string expectedStatus)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        (await SetLimitsAsync(client, trip.InviteCode, new() { ["Food"] = 100m }, ct)).EnsureSuccessStatusCode();
        (await AddExpenseAsync(client, trip.InviteCode, trip.OrganizerId, "Food", spent, ct)).EnsureSuccessStatusCode();

        var summary = await client.GetFromJsonAsync<JsonElement>(
            $"/api/Budget/summary?tripCode={Uri.EscapeDataString(trip.InviteCode)}", ct);

        var food = summary.GetProperty("results").EnumerateArray()
            .Single(result => result.GetProperty("category").GetString() == "Food");
        Assert.Equal(expectedStatus, food.GetProperty("status").GetString());
        Assert.Equal(spent, summary.GetProperty("totalSpent").GetDecimal());
    }

    [Fact]
    public async Task Summary_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.GetAsync("/api/Budget/summary?tripCode=NOPE0000", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    
    [Fact]
    public async Task Settlement_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.GetAsync("/api/Budget/settlement?tripCode=NOPE0000", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Settlement_ForExistingTrip_ReturnsOk()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await client.GetAsync(
            $"/api/Budget/settlement?tripCode={Uri.EscapeDataString(trip.InviteCode)}", ct);

        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Export_ForUnknownTrip_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await client.GetAsync($"/api/Budget/export/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Export_ForExistingTrip_ReturnsAPdfFile()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);

        using var response = await client.GetAsync($"/api/Budget/export/{trip.Id}", ct);

        response.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync(ct);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
    }
}