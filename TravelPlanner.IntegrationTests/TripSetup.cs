using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

internal sealed record TestTrip(Guid Id, string InviteCode, Guid OrganizerId);

internal static class TripSetup
{
    public static async Task<TestTrip> CreateTripAsync(
        this HttpClient client,
        CancellationToken cancellationToken,
        string name = "Integration trip")
    {
        var start = DateTime.Today.AddDays(3);
        using var response = await client.PostAsJsonAsync(
            "/api/Trip/create",
            new CreateTripRequest(name, "Vilnius", start, start.AddDays(1), "Organizer"),
            cancellationToken);
        response.EnsureSuccessStatusCode();

        var trip = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var organizerId = trip.GetProperty("participants")
            .EnumerateObject().Single().Value.GetProperty("id").GetGuid();

        return new TestTrip(
            trip.GetProperty("id").GetGuid(),
            trip.GetProperty("inviteCode").GetString()!,
            organizerId);
    }

    public static async Task AddActivityAsync(
        this HttpClient client,
        Guid tripId,
        string name,
        double latitude,
        double longitude,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/trips/{tripId}/activities",
            new AddActivityRequest(name, "Food", latitude, longitude, 1.0, 10m, false),
            cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}