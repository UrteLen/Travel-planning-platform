using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TravelPlanner.Enums;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class ApplyRouteIntegrationTests(ApiFactory factory)
{
    [Fact]
    public async Task TravelServiceUnavailable_DoesNotSavePartialSchedule()
    {
        var ct = TestContext.Current.CancellationToken;
        using var online = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<ITravelTimeEstimator, StraightLineTravelTimeEstimator>()));
        using var client = await online.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        await client.AddActivityAsync(trip.Id, "Museum", 54, 25, ct);
        await client.AddActivityAsync(trip.Id, "Tower", 54.01, 25, ct);
        var start = DateTime.Today.AddDays(3).AddHours(9);
        using var result = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate",
            new GeneratePlanRequest(54, 25, start, ScheduleTravelMode.Walk, "Anna"), ct);
        result.EnsureSuccessStatusCode();
        var visits = (await result.Content.ReadFromJsonAsync<PlannedVisitResponse[]>(ct))!;
        var schedule = $"/api/trips/{trip.Id}/scheduled-activities";
        var url = $"{schedule}/apply-route/{visits[0].Id}";
        using var offline = factory.CreateClient();
        offline.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        using var failed = await offline.PostAsync(url, null, ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, failed.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!);

        using var retry = await client.PostAsync(url, null, ct);
        Assert.True(retry.IsSuccessStatusCode, await retry.Content.ReadAsStringAsync(ct));
        Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!.Length);
    }

    [Fact]
    public async Task MovedVisit_IsSkippedUntilRemovedFromCalendar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        await client.AddActivityAsync(trip.Id, "Museum", 54, 25, ct);
        var start = DateTime.Today.AddDays(3).AddHours(9);
        using var generated = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate",
            new GeneratePlanRequest(54, 25, start, ScheduleTravelMode.Walk, "Anna"), ct);
        generated.EnsureSuccessStatusCode();
        var visit = Assert.Single((await generated.Content.ReadFromJsonAsync<PlannedVisitResponse[]>(ct))!);
        var schedule = $"/api/trips/{trip.Id}/scheduled-activities";
        var apply = $"{schedule}/apply-route/{visit.Id}";
        (await client.PostAsync(apply, null, ct)).EnsureSuccessStatusCode();
        var entry = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!);
        var url = $"{schedule}/{entry.GetProperty("id").GetGuid()}";
        var moved = new UpdateScheduledActivityRequest(start.AddHours(3), ScheduleTravelMode.Drive);
        (await client.PutAsJsonAsync(url, moved, ct)).EnsureSuccessStatusCode();

        (await client.PostAsync(apply, null, ct)).EnsureSuccessStatusCode();
        var kept = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!);
        Assert.Equal(visit.Id, kept.GetProperty("sourceVisitId").GetGuid());
        Assert.Equal(moved.StartTime, kept.GetProperty("startTime").GetDateTime());

        (await client.DeleteAsync(url, ct)).EnsureSuccessStatusCode();
        (await client.PostAsync(apply, null, ct)).EnsureSuccessStatusCode();
        var added = Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!);
        Assert.Equal(start, added.GetProperty("startTime").GetDateTime());
    }

    [Fact]
    public async Task RegeneratedRoute_KeepsAppliedVisitAndAddsOnlyNewActivity()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        var start = DateTime.Today.AddDays(3).AddHours(9);
        var plan = $"/api/Plan/{trip.Id}/generate";
        var schedule = $"/api/trips/{trip.Id}/scheduled-activities";

        await client.AddActivityAsync(trip.Id, "Museum", 54, 25, ct);
        using var first = await client.PostAsJsonAsync(plan,
            new GeneratePlanRequest(54, 25, start, ScheduleTravelMode.Walk, "Anna"), ct);
        first.EnsureSuccessStatusCode();
        var original = Assert.Single((await first.Content.ReadFromJsonAsync<PlannedVisitResponse[]>(ct))!);
        (await client.PostAsync($"{schedule}/apply-route/{original.Id}", null, ct)).EnsureSuccessStatusCode();

        await client.AddActivityAsync(trip.Id, "Tower", 54, 25, ct);
        using var second = await client.PostAsJsonAsync(plan,
            new GeneratePlanRequest(54, 25, start.AddHours(5), ScheduleTravelMode.Drive, "Anna"), ct);
        second.EnsureSuccessStatusCode();
        var visits = (await second.Content.ReadFromJsonAsync<PlannedVisitResponse[]>(ct))!;
        Assert.NotEqual(original.Id, visits.Single(v => v.ActivityId == original.ActivityId).Id);

        using var applied = await client.PostAsync($"{schedule}/apply-route/{visits[0].Id}", null, ct);
        applied.EnsureSuccessStatusCode();
        Assert.Equal(1, (await applied.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("added").GetInt32());
        var entries = (await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!;
        Assert.Equal(2, entries.Length);
        var museum = entries.Single(e => e.GetProperty("activity").GetProperty("id").GetGuid() == original.ActivityId);
        Assert.Equal(start, museum.GetProperty("startTime").GetDateTime());
        Assert.Equal("Walk", museum.GetProperty("travelMode").GetString());
        Assert.Contains(entries, e => e.GetProperty("sourceVisitId").GetGuid() == visits.Single(v => v.Name == "Tower").Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ApplyRoute_UsesStoredVisitsAndPreservesManualEntries(bool conflict)
    {
        var ct = TestContext.Current.CancellationToken;
        using var online = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddScoped<ITravelTimeEstimator, StraightLineTravelTimeEstimator>()));
        using var client = await online.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        await client.AddActivityAsync(trip.Id, "Museum", 54, 25, ct);
        await client.AddActivityAsync(trip.Id, "Tower", 54, 25, ct);
        var start = DateTime.Today.AddDays(3).AddHours(9);
        var plan = $"/api/Plan/{trip.Id}";
        var schedule = $"/api/trips/{trip.Id}/scheduled-activities";
        using var generated = await client.PostAsJsonAsync($"{plan}/generate",
            new GeneratePlanRequest(54, 25, start, ScheduleTravelMode.Drive, "Anna"), ct);
        generated.EnsureSuccessStatusCode();
        var original = (await generated.Content.ReadFromJsonAsync<PlannedVisitResponse[]>(ct))!;
        Assert.All(original, visit => Assert.Equal(ScheduleTravelMode.Drive, visit.TravelMode));
        var history = (await client.GetFromJsonAsync<JsonElement[]>($"{plan}/history", ct))!;
        var version = history.Max(v => v.GetProperty("versionNumber").GetInt32());
        (await client.PostAsync($"{plan}/restore/{version}?changedBy=Anna", null, ct)).EnsureSuccessStatusCode();
        var visits = (await client.GetFromJsonAsync<PlannedVisitResponse[]>(plan, ct))!;
        Assert.Equal(2, visits.Length);
        Assert.All(visits, visit => Assert.Equal(ScheduleTravelMode.Drive, visit.TravelMode));
        Assert.Equal(original[0].ActivityId, visits[0].ActivityId);
        using var stale = await client.PostAsync($"{schedule}/apply-route/{original[0].Id}", null, ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var url = $"{schedule}/apply-route/{visits[0].Id}";
        using var outsider = await factory.CreateLoggedInClientAsync(ct);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PostAsync(url, null, ct)).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsync(url, null, ct)).StatusCode);

        var manual = new ScheduleActivityRequest(visits[0].ActivityId!.Value,
            start.AddHours(conflict ? 1 : 5), ScheduleTravelMode.Walk);
        (await client.PostAsJsonAsync(schedule, manual, ct)).EnsureSuccessStatusCode();
        using var result = await client.PostAsync(url, null, ct);
        if (conflict)
        {
            Assert.Equal(HttpStatusCode.Conflict, result.StatusCode);
            Assert.Contains(visits[1].Name, await result.Content.ReadAsStringAsync(ct));
            Assert.Single((await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!);
            return;
        }

        result.EnsureSuccessStatusCode();
        Assert.Equal(2, (await result.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("added").GetInt32());
        using var repeated = await client.PostAsync(url, null, ct);
        Assert.Equal(0, (await repeated.Content.ReadFromJsonAsync<JsonElement>(ct)).GetProperty("added").GetInt32());
        var entries = (await client.GetFromJsonAsync<JsonElement[]>(schedule, ct))!;
        Assert.Equal(3, entries.Length);
        foreach (var visit in visits)
        {
            Assert.Contains(entries, e => e.GetProperty("activity").GetProperty("id").GetGuid() == visit.ActivityId
                && e.GetProperty("startTime").GetDateTime() == visit.ArrivalTime
                && e.GetProperty("travelMode").GetString() == "Drive");
        }
        Assert.Contains(entries, e => e.GetProperty("startTime").GetDateTime() == manual.StartTime);
    }
}
