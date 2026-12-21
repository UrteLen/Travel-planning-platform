using System.Net;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class SummaryExportIntegrationTests
{
    private readonly ApiFactory _factory;

    public SummaryExportIntegrationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Export_WithoutSigningIn_ReturnsUnauthorized()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync($"/api/Budget/export/{Guid.NewGuid()}", ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Export_ForASignedInUserWhoIsNotAMember_ReturnsNotFound()
    {
        var ct = TestContext.Current.CancellationToken;
        using var organizer = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await organizer.CreateTripAsync(ct);
        using var outsider = await _factory.CreateLoggedInClientAsync(ct);

        using var response = await outsider.GetAsync($"/api/Budget/export/{trip.Id}", ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}