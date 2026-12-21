using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class ActivityManagementErrorPathsIntegrationTests(ApiFactory factory)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly AddActivityRequest Valid = new("Museum", "Activities", 54, 25, 1);
    private static readonly DateTime Start = DateTime.Today.AddDays(3).AddHours(10);

    private static string Activities(Guid tripId) => $"/api/trips/{tripId}/activities";
    private static string Schedule(Guid tripId) => $"/api/trips/{tripId}/scheduled-activities";
    private static string Votes(Guid tripId, Guid activityId) => $"{Activities(tripId)}/{activityId}/votes";

    private async Task<(HttpClient Client, TestTrip Trip, Guid ActivityId)> TripWithActivityAsync()
    {
        var client = await factory.CreateLoggedInClientAsync(Token);
        var trip = await client.CreateTripAsync(Token);
        using var response = await client.PostAsJsonAsync(Activities(trip.Id), Valid, Token);
        response.EnsureSuccessStatusCode();
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("id").GetGuid();
        return (client, trip, id);
    }

    private static async Task<HttpResponseMessage> ImportAsync(HttpClient client, Guid tripId, string json)
    {
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(json));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        content.Add(file, "file", "activities.json");
        return await client.PostAsync($"{Activities(tripId)}/import", content, Token);
    }

    // ---------- add ----------

    [Fact]
    public async Task AddActivity_WhenTripDoesNotExist_ReturnsNotFound()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);

        using var response = await client.PostAsJsonAsync(Activities(Guid.NewGuid()), Valid, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddActivity_WhenWeeklyAndDailyHoursAreMixed_ReturnsBadRequest(bool useOpeningTime)
    {
        var (client, trip, _) = await TripWithActivityAsync();
        var request = Valid with
        {
            WeeklyHours = [new OpeningPeriod(1, 540, 1020)],
            OpeningTime = useOpeningTime ? TimeSpan.FromHours(9) : null,
            ClosingTime = useOpeningTime ? null : TimeSpan.FromHours(17)
        };

        using var response = await client.PostAsJsonAsync(Activities(trip.Id), request, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("weekly or daily", await response.Content.ReadAsStringAsync(Token));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1e300)]
    public async Task AddActivity_WhenDurationIsNotUsable_ReturnsBadRequest(double hours)
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await client.PostAsJsonAsync(Activities(trip.Id), Valid with { DurationHours = hours }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- update / delete ----------

    [Fact]
    public async Task UpdateAndDelete_WhenTripDoesNotExist_ReturnNotFound()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);
        var item = $"{Activities(Guid.NewGuid())}/{Guid.NewGuid()}";

        using var update = await client.PutAsJsonAsync(item, Valid, Token);
        using var delete = await client.DeleteAsync(item, Token);

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task UpdateAndDelete_WhenActivityIsNotInTheTrip_ReturnNotFound()
    {
        var (client, trip, _) = await TripWithActivityAsync();
        var item = $"{Activities(trip.Id)}/{Guid.NewGuid()}";

        using var update = await client.PutAsJsonAsync(item, Valid, Token);
        using var delete = await client.DeleteAsync(item, Token);

        Assert.Equal(HttpStatusCode.NotFound, update.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Theory]
    [InlineData("Nope", 1.0)]
    [InlineData("Activities", 0.0)]
    [InlineData("Activities", 1e300)]
    public async Task UpdateActivity_WhenInputIsInvalid_ReturnsBadRequest(string category, double hours)
    {
        var (client, trip, activityId) = await TripWithActivityAsync();

        using var response = await client.PutAsJsonAsync(
            $"{Activities(trip.Id)}/{activityId}", Valid with { Category = category, DurationHours = hours }, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- prioritized / selected ----------

    [Fact]
    public async Task PrioritizedAndSelected_WhenTripDoesNotExist_ReturnNotFound()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);
        var url = Activities(Guid.NewGuid());

        using var prioritized = await client.GetAsync($"{url}/prioritized", Token);
        using var selected = await client.GetAsync($"{url}/selected?budget=10&hours=2", Token);

        Assert.Equal(HttpStatusCode.NotFound, prioritized.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, selected.StatusCode);
    }

    [Theory]
    [InlineData("budget=-1&hours=2", "Budget must be non-negative.")]
    [InlineData("budget=10", "Hours are required")]
    [InlineData("hours=-1", "Hours are required")]
    [InlineData("hours=1e300", "Hours value is too large.")]
    public async Task SelectedActivities_WhenQueryIsInvalid_ReturnsBadRequest(string query, string expected)
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await client.GetAsync($"{Activities(trip.Id)}/selected?{query}", Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(expected, await response.Content.ReadAsStringAsync(Token));
    }

    // ---------- import ----------

    [Fact]
    public async Task Import_WithAValidFile_AddsTheActivities()
    {
        var (client, trip, _) = await TripWithActivityAsync();
        const string json = """[{"name":"Cathedral","category":"Activities","latitude":54.68,"longitude":25.28,"durationHours":1}]""";

        using var response = await ImportAsync(client, trip.Id, json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var all = await client.GetFromJsonAsync<JsonElement[]>($"{Activities(trip.Id)}/prioritized", Token);
        Assert.Equal(2, all!.Length);
    }

    [Fact]
    public async Task Import_WhenTripDoesNotExist_ReturnsNotFound()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);
        const string json = """[{"name":"Cathedral","category":"Activities","latitude":54.68,"longitude":25.28,"durationHours":1}]""";

        using var response = await ImportAsync(client, Guid.NewGuid(), json);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("""[{"name":"X","category":"Nope","latitude":1,"longitude":1,"durationHours":1}]""")]
    [InlineData("""[{"name":"X","category":"Activities","latitude":1,"longitude":1,"durationHours":1e300}]""")]
    public async Task Import_WhenAnActivityIsInvalid_ReturnsBadRequest(string json)
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await ImportAsync(client, trip.Id, json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ---------- votes ----------

    [Fact]
    public async Task VoteResults_WhenTripOrActivityIsMissing_ReturnsNotFound()
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var noTrip = await client.GetAsync($"{Votes(Guid.NewGuid(), Guid.NewGuid())}/results", Token);
        using var noActivity = await client.GetAsync($"{Votes(trip.Id, Guid.NewGuid())}/results", Token);

        Assert.Equal(HttpStatusCode.NotFound, noTrip.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noActivity.StatusCode);
    }

    [Fact]
    public async Task VoteResults_ForAParticipantWhoNeverVoted_HasNoParticipantVote()
    {
        var (client, trip, activityId) = await TripWithActivityAsync();

        var body = await client.GetFromJsonAsync<JsonElement>(
            $"{Votes(trip.Id, activityId)}/results?participantId={trip.OrganizerId}", Token);

        Assert.Equal(JsonValueKind.Null, body.GetProperty("participantVote").ValueKind);
    }

    [Fact]
    public async Task Vote_WhenTripDoesNotExist_ReturnsNotFound()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);

        using var response = await client.PutAsJsonAsync(
            $"{Votes(Guid.NewGuid(), Guid.NewGuid())}/{Guid.NewGuid()}", new { voteType = "Upvote" }, Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RemoveVote_WhenTripDoesNotExist_ReturnsNotFound()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);

        using var response = await client.DeleteAsync(
            $"{Votes(Guid.NewGuid(), Guid.NewGuid())}/{Guid.NewGuid()}", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RemoveVote_WhenParticipantActivityOrVoteIsMissing_ReturnsNotFound()
    {
        var (client, trip, activityId) = await TripWithActivityAsync();

        // The participant is rejected by VotingParticipantOwnerFilter (empty 404); the others come from the service.
        using var noParticipant = await client.DeleteAsync($"{Votes(trip.Id, activityId)}/{Guid.NewGuid()}", Token);
        using var noActivity = await client.DeleteAsync($"{Votes(trip.Id, Guid.NewGuid())}/{trip.OrganizerId}", Token);
        using var noVote = await client.DeleteAsync($"{Votes(trip.Id, activityId)}/{trip.OrganizerId}", Token);

        Assert.Equal(HttpStatusCode.NotFound, noParticipant.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noActivity.StatusCode);
        Assert.Contains("Activity not found", await noActivity.Content.ReadAsStringAsync(Token));
        Assert.Equal(HttpStatusCode.NotFound, noVote.StatusCode);
        Assert.Contains("Vote not found", await noVote.Content.ReadAsStringAsync(Token));
    }

    // ---------- scheduling ----------

    [Fact]
    public async Task ScheduleActivity_WhenActivityIdIsEmpty_ReturnsBadRequest()
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await client.PostAsJsonAsync(
            Schedule(trip.Id), new ScheduleActivityRequest(Guid.Empty, Start, ScheduleTravelMode.Walk), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ScheduleActivity_WhenActivityIsNotInTheTrip_ReturnsNotFound()
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await client.PostAsJsonAsync(
            Schedule(trip.Id), new ScheduleActivityRequest(Guid.NewGuid(), Start, ScheduleTravelMode.Walk), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RemoveScheduledActivity_WhenItDoesNotExist_ReturnsNotFound()
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await client.DeleteAsync($"{Schedule(trip.Id)}/{Guid.NewGuid()}", Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PreviewTravelTime_WhenRequestIsInvalid_ReturnsBadRequest()
    {
        var (client, trip, _) = await TripWithActivityAsync();

        using var response = await client.PostAsJsonAsync(
            $"{Schedule(trip.Id)}/travel-time-preview",
            new TravelTimePreviewRequest(Guid.Empty, Start, ScheduleTravelMode.Walk, null), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PreviewTravelTime_WhenActivityOrScheduledEntryIsMissing_ReturnsNotFound()
    {
        var (client, trip, activityId) = await TripWithActivityAsync();
        var url = $"{Schedule(trip.Id)}/travel-time-preview";

        using var noActivity = await client.PostAsJsonAsync(
            url, new TravelTimePreviewRequest(Guid.NewGuid(), Start, ScheduleTravelMode.Walk, null), Token);
        using var noEntry = await client.PostAsJsonAsync(
            url, new TravelTimePreviewRequest(activityId, Start, ScheduleTravelMode.Walk, Guid.NewGuid()), Token);

        Assert.Equal(HttpStatusCode.NotFound, noActivity.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, noEntry.StatusCode);
    }
}