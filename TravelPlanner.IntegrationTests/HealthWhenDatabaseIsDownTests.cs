using System.Net;

namespace TravelPlanner.IntegrationTests;
[Collection("Api")]
public class HealthWhenDatabaseIsDownTests
{
    private static readonly string[] EnvironmentNames =
        ["ConnectionStrings__Default", "Jwt__Key", "GoogleRoutes__ApiKey"];

    [Fact]
    public async Task Ready_WhenTheDatabaseStopsAfterStartup_Returns503WhileLiveStaysHealthy()
    {
        var ct = TestContext.Current.CancellationToken;
        var previous = EnvironmentNames.ToDictionary(name => name, Environment.GetEnvironmentVariable);

        try
        {
            await using var factory = new ApiFactory();
            await factory.InitializeAsync();
            using var client = factory.CreateClient();

            using var whileUp = await client.GetAsync("/health/ready", ct);
            Assert.Equal(HttpStatusCode.OK, whileUp.StatusCode);

            await factory.StopDatabaseAsync();

            using var whileDown = await client.GetAsync("/health/ready", ct);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, whileDown.StatusCode);
            Assert.Equal("Unhealthy", await whileDown.Content.ReadAsStringAsync(ct));

            using var live = await client.GetAsync("/health/live", ct);
            Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        }
        finally
        {
            foreach (var (name, value) in previous)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }
    }
}