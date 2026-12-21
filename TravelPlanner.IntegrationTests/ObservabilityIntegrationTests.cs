using System.Net;
using TravelPlanner.Requests;
using System.Net.Http.Json;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class ObservabilityIntegrationTests
{
    private readonly ApiFactory _factory;

    public ObservabilityIntegrationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Live_ReturnsHealthy()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/health/live", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public async Task Ready_WhenTheDatabaseIsUp_ReturnsHealthy()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync("/health/ready", ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(ct));
    }

    [Fact]
    public async Task Metrics_AfterARequest_IncludeHttpServerMetrics()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();
        (await client.GetAsync($"/api/Trip/{Guid.NewGuid()}", ct)).Dispose();

        var metrics = await client.GetStringAsync("/metrics", ct);

        Assert.Contains("http_server_request_duration", metrics);
    }

    [Fact]
    public async Task Metrics_AfterAddingAnExpense_IncludeTheCustomCounter()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        using var expense = await client.PostAsJsonAsync(
            "/api/Budget/expense",
            new AddExpenseRequest
            {
                TripCode = trip.InviteCode,
                ParticipantId = trip.OrganizerId,
                Category = "Food",
                Amount = 12m
            },
            ct);
        expense.EnsureSuccessStatusCode();

        var metrics = await client.GetStringAsync("/metrics", ct);

        Assert.Contains("travelplanner_expenses_added", metrics);
        Assert.Contains("category=\"Food\"", metrics);
    }
}