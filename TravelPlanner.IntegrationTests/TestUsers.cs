using Microsoft.AspNetCore.Mvc.Testing;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using TravelPlanner.Requests;
using TravelPlanner.Responses;

namespace TravelPlanner.IntegrationTests;

internal static class TestUsers
{
    public static async Task<HttpClient> CreateLoggedInClientAsync(
        this WebApplicationFactory<Program> factory,
        CancellationToken cancellationToken,
        string displayName = "Integration Test User")
    {
        var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/register",
            new RegisterRequest(
                $"integration-{Guid.NewGuid():N}@example.com",
                displayName,
                "IntegrationTest123!"),
            cancellationToken);
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken);
        Assert.NotNull(auth);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }
}