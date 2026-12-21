using System.Net;
using System.Net.Http.Json;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class RegistrationRaceIntegrationTests
{
    private readonly ApiFactory _factory;

    public RegistrationRaceIntegrationTests(ApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_WhenManyRequestsUseTheSameEmailAtOnce_CreatesExactlyOneAccount()
    {
        var ct = TestContext.Current.CancellationToken;
        var email = $"race-{Guid.NewGuid():N}@example.com";
        var request = new RegisterRequest(email, "Race User", "IntegrationTest123!");
        var start = new TaskCompletionSource();

        var attempts = Enumerable.Range(0, 12).Select(async _ =>
        {
            using var client = _factory.CreateClient();
            await start.Task;
            using var response = await client.PostAsJsonAsync("/api/Auth/register", request, ct);
            return response.StatusCode;
        }).ToList();

        start.SetResult();
        var statuses = await Task.WhenAll(attempts);

        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(11, statuses.Count(s => s == HttpStatusCode.Conflict));
    }
}