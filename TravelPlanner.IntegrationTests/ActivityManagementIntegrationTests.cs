using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class ActivityManagementIntegrationTests(ApiFactory factory)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AddActivity_RejectsOverlappingWeeklyHours()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);
        var trip = await client.CreateTripAsync(Token);
        var request = new AddActivityRequest("Museum", "Activities", 54, 25, 1,
            WeeklyHours: [new(1, 540, 720), new(1, 700, 1020)]);
        using var response = await client.PostAsJsonAsync($"/api/trips/{trip.Id}/activities", request, Token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task MemberCanEditActivityAndDeleteItsCalendarEntries()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);
        var trip = await client.CreateTripAsync(Token);
        var url = $"/api/trips/{trip.Id}/activities";
        var schedule = $"/api/trips/{trip.Id}/scheduled-activities";
        var request = new AddActivityRequest("Museum", "Activities", 54, 25, 1);
        using var created = await client.PostAsJsonAsync(url, request, Token);
        created.EnsureSuccessStatusCode();
        var id = (await created.Content.ReadFromJsonAsync<JsonElement>(Token)).GetProperty("id").GetGuid();
        var item = $"{url}/{id}";
        var start = DateTime.Today.AddDays(3).AddHours(10);
        var edit = request with
        {
            Name = "Gallery", DurationHours = 2, Latitude = 55,
            WeeklyHours = [new OpeningPeriod((int)start.DayOfWeek, 540, 1080)]
        };

        using var updated = await client.PutAsJsonAsync(item, edit, Token);
        updated.EnsureSuccessStatusCode();
        var saved = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>($"{url}/prioritized", Token))!);
        Assert.Equal("Gallery", saved.GetProperty("name").GetString());
        Assert.Equal(55, saved.GetProperty("location").GetProperty("latitude").GetDouble());
        Assert.Equal(540, saved.GetProperty("weeklyHours")[0].GetProperty("startMinute").GetInt32());

        using var scheduled = await client.PostAsJsonAsync(schedule,
            new ScheduleActivityRequest(id, start, ScheduleTravelMode.Walk), Token);
        scheduled.EnsureSuccessStatusCode();
        using var conflict = await client.PutAsJsonAsync(item, edit with { WeeklyHours = null }, Token);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        using var renamed = await client.PutAsJsonAsync(item, edit with { Name = "Art gallery" }, Token);
        renamed.EnsureSuccessStatusCode();

        using var deleted = await client.DeleteAsync(item, Token);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>(schedule, Token))!);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>($"{url}/prioritized", Token))!);
    }

    [Fact]
    public async Task NonMemberCannotEditOrDeleteActivity()
    {
        using var client = await factory.CreateLoggedInClientAsync(Token);
        using var outsider = await factory.CreateLoggedInClientAsync(Token);
        var trip = await client.CreateTripAsync(Token);
        var url = $"/api/trips/{trip.Id}/activities";
        await client.AddActivityAsync(trip.Id, "Cafe", 54, 25, Token);
        var activity = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>($"{url}/prioritized", Token))!);
        var item = $"{url}/{activity.GetProperty("id").GetGuid()}";
        using var edit = await outsider.PutAsJsonAsync(item, new AddActivityRequest("Other", "Food", 54, 25, 1), Token);
        using var delete = await outsider.DeleteAsync(item, Token);
        Assert.Equal(HttpStatusCode.NotFound, edit.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }
}
