using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json.Serialization;
using System.Text.Json;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.IntegrationTests;

[Collection("Api")]
public class ActivitySchedulingIntegrationTests
{
    private readonly ApiFactory _factory;

    public ActivitySchedulingIntegrationTests(ApiFactory factory) => _factory = factory;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ScheduledActivity_CanBeCreatedUpdatedAndDeleted(bool submitCompetingRequest)
    {
        using var client = _factory.CreateClient();
        var cancellationToken = TestContext.Current.CancellationToken;
        var token = await RegisterTestUserAsync(client, cancellationToken);

        Assert.False(string.IsNullOrWhiteSpace(token));

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

        var tripDate = DateTime.Today.AddDays(1);
        var tripRequest = new CreateTripRequest(
            "Integration test trip",
            "Vilnius",
            tripDate,
            tripDate,
            "Integration Test User");

        using var tripResponse = await client.PostAsJsonAsync(
            "/api/Trip/create",
            tripRequest,
            cancellationToken);
        tripResponse.EnsureSuccessStatusCode();

        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        jsonOptions.Converters.Add(new JsonStringEnumConverter());

        var trip = await tripResponse.Content.ReadFromJsonAsync<TripResponse>(
            jsonOptions,
            cancellationToken);
        Assert.NotNull(trip);

        var tripId = trip.Id;

        var activityRequest = new AddActivityRequest(
            Name: "Museum",
            Category: "Activities",
            Latitude: 54.6872,
            Longitude: 25.2797,
            DurationHours: 1);

        using var activityResponse = await client.PostAsJsonAsync(
            $"/api/trips/{tripId}/activities",
            activityRequest,
            cancellationToken);
        activityResponse.EnsureSuccessStatusCode();

        var activity = await activityResponse.Content.ReadFromJsonAsync<ActivityResponse>(
            jsonOptions,
            cancellationToken);
        Assert.NotNull(activity);

        var startTime = tripDate.AddHours(10);
        var scheduleRequest = new ScheduleActivityRequest(activity.Id, startTime, ScheduleTravelMode.Drive);

        var scheduleUrl = $"/api/trips/{tripId}/scheduled-activities";
        if (submitCompetingRequest)
        {
            var responses = await Task.WhenAll(
                client.PostAsJsonAsync(scheduleUrl, scheduleRequest, cancellationToken),
                client.PostAsJsonAsync(scheduleUrl, scheduleRequest, cancellationToken));
            using var first = responses[0];
            using var second = responses[1];

            Assert.Contains(responses, response => response.IsSuccessStatusCode);
            Assert.Contains(responses, response => response.StatusCode == System.Net.HttpStatusCode.Conflict);
        }
        else
        {
            using var scheduleResponse = await client.PostAsJsonAsync(
                scheduleUrl, scheduleRequest, cancellationToken);
            scheduleResponse.EnsureSuccessStatusCode();
        }

        var date = tripDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        using var dailyScheduleResponse = await client.GetAsync(
            $"/api/trips/{tripId}/scheduled-activities?date={date}",
            cancellationToken);
        dailyScheduleResponse.EnsureSuccessStatusCode();

        var dailySchedule = await dailyScheduleResponse.Content.ReadFromJsonAsync<JsonElement[]>(
            cancellationToken);

        Assert.NotNull(dailySchedule);
        var scheduledActivity = Assert.Single(dailySchedule);
        Assert.Equal(activity.Id, scheduledActivity.GetProperty("activity").GetProperty("id").GetGuid());
        Assert.Equal(startTime, scheduledActivity.GetProperty("startTime").GetDateTime());

        var scheduledActivityId = scheduledActivity.GetProperty("id").GetGuid();
        var updatedStartTime = startTime.AddHours(1);
        var updateRequest = new UpdateScheduledActivityRequest(updatedStartTime, ScheduleTravelMode.Transit);

        using var updateResponse = await client.PutAsJsonAsync(
            $"/api/trips/{tripId}/scheduled-activities/{scheduledActivityId}",
            updateRequest,
            cancellationToken);
        updateResponse.EnsureSuccessStatusCode();

        using var updatedScheduleResponse = await client.GetAsync(
            $"/api/trips/{tripId}/scheduled-activities?date={date}",
            cancellationToken);
        updatedScheduleResponse.EnsureSuccessStatusCode();

        var updatedSchedule = await updatedScheduleResponse.Content
            .ReadFromJsonAsync<JsonElement[]>(cancellationToken);
        Assert.NotNull(updatedSchedule);

        var updatedActivity = Assert.Single(updatedSchedule);
        Assert.Equal(scheduledActivityId, updatedActivity.GetProperty("id").GetGuid());
        Assert.Equal(updatedStartTime, updatedActivity.GetProperty("startTime").GetDateTime());

        Assert.Equal("Transit", updatedActivity.GetProperty("travelMode").GetString());

        if (!submitCompetingRequest)
        {
            using var outsider = _factory.CreateClient();
            var entryUrl = $"{scheduleUrl}/{scheduledActivityId}";
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var expected = attempt == 0 ? HttpStatusCode.Unauthorized : HttpStatusCode.NotFound;
                if (attempt == 1)
                {
                    outsider.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                        "Bearer", await RegisterTestUserAsync(outsider, cancellationToken));
                }

                using var read = await outsider.GetAsync(scheduleUrl, cancellationToken);
                using var create = await outsider.PostAsJsonAsync(scheduleUrl, scheduleRequest, cancellationToken);
                using var update = await outsider.PutAsJsonAsync(entryUrl, updateRequest, cancellationToken);
                using var delete = await outsider.DeleteAsync(entryUrl, cancellationToken);
                using var preview = await outsider.PostAsJsonAsync(
                    $"{scheduleUrl}/travel-time-preview", scheduleRequest, cancellationToken);

                Assert.Equal(expected, read.StatusCode);
                Assert.Equal(expected, create.StatusCode);
                Assert.Equal(expected, update.StatusCode);
                Assert.Equal(expected, delete.StatusCode);
                Assert.Equal(expected, preview.StatusCode);
            }

            var secondRequest = activityRequest with { Name = "Park", Latitude = 54.71 };
            using var secondResponse = await client.PostAsJsonAsync(
                $"/api/trips/{tripId}/activities", secondRequest, cancellationToken);
            secondResponse.EnsureSuccessStatusCode();
            var park = await secondResponse.Content.ReadFromJsonAsync<ActivityResponse>(jsonOptions, cancellationToken);
            Assert.NotNull(park);

            var previewRequest = new TravelTimePreviewRequest(
                park.Id, updatedStartTime.AddMinutes(30), ScheduleTravelMode.Drive, null);
            using var overlap = await client.PostAsJsonAsync(
                $"{scheduleUrl}/travel-time-preview", previewRequest, cancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, overlap.StatusCode);

            using var unavailable = await client.PostAsJsonAsync(
                $"{scheduleUrl}/travel-time-preview",
                previewRequest with { StartTime = updatedStartTime.AddHours(2) }, cancellationToken);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        }

        using var deleteResponse = await client.DeleteAsync(
            $"/api/trips/{tripId}/scheduled-activities/{scheduledActivityId}",
            cancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.NoContent, deleteResponse.StatusCode);

        using var scheduleAfterDeleteResponse = await client.GetAsync(
            $"/api/trips/{tripId}/scheduled-activities?date={date}",
            cancellationToken);
        scheduleAfterDeleteResponse.EnsureSuccessStatusCode();

        var scheduleAfterDelete = await scheduleAfterDeleteResponse.Content
            .ReadFromJsonAsync<JsonElement[]>(cancellationToken);
        Assert.NotNull(scheduleAfterDelete);
        Assert.Empty(scheduleAfterDelete);
    }

    [Fact]
    public async Task ScheduleActivityAsync_WhenNextTravelModeChangesDuringEstimation_RejectsStaleSchedule()
    {
        var ct = TestContext.Current.CancellationToken;
        using var writer = _factory.Services.CreateScope();
        var db = writer.ServiceProvider.GetRequiredService<TravelPlannerDbContext>();
        var day = DateTime.UtcNow.Date.AddDays(1);
        var museum = new TripActivity("Museum", Category.Activities, new GeoLocation(54.68, 25.28), TimeSpan.FromHours(1));
        var park = new TripActivity("Park", Category.Activities, new GeoLocation(54.71, 25.28), TimeSpan.FromHours(1));
        var start = DateTime.SpecifyKind(day.AddHours(10), DateTimeKind.Unspecified);
        var next = new ScheduledActivity(park, start.AddHours(2)) { TravelMode = ScheduleTravelMode.Drive };
        var trip = new Trip
        {
            StartDate = day,
            EndDate = day,
            Activities = [museum, park],
            ScheduledActivities = [next]
        };
        db.Trips.Add(trip);
        await db.SaveChangesAsync(ct);

        using var reader = _factory.Services.CreateScope();
        var estimator = new ModeChangingEstimator(db, next);
        var service = ActivatorUtilities.CreateInstance<ActivityManagementService>(
            reader.ServiceProvider, new ActivitySchedulingService(estimator));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ScheduleActivityAsync(trip.Id, museum.Id, start, ScheduleTravelMode.Walk));

        Assert.Contains("The schedule changed", error.Message);
        var saved = await db.Trips.AsNoTracking().Include(t => t.ScheduledActivities)
            .SingleAsync(t => t.Id == trip.Id, ct);
        Assert.Equal(ScheduleTravelMode.Walk, Assert.Single(saved.ScheduledActivities).TravelMode);
    }

    private sealed class ModeChangingEstimator(TravelPlannerDbContext db, ScheduledActivity next) : ITravelTimeEstimator
    {
        public async Task<TimeSpan> EstimateAsync(GeoLocation origin, GeoLocation destination,
            ScheduleTravelMode travelMode, DateTime departureTime, TimeZoneInfo? timeZone = null,
            CancellationToken cancellationToken = default)
        {
            Assert.Equal(ScheduleTravelMode.Drive, travelMode);
            next.TravelMode = ScheduleTravelMode.Walk;
            await db.SaveChangesAsync(cancellationToken);
            return TimeSpan.FromMinutes(10);
        }
    }

    [Fact]
    public async Task WeeklyHours_RejectLunchBreakAndClosedDayAndDelayGeneratedVisit()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        var day = DateTime.Today.AddDays(3);
        var weekday = (int)day.DayOfWeek;
        var url = $"/api/trips/{trip.Id}";
        var request = new AddActivityRequest("Museum", "Activities", 54, 25, 1,
            WeeklyHours: [new(weekday, 540, 720), new(weekday, 780, 1020)]);

        using var added = await client.PostAsJsonAsync($"{url}/activities", request, ct);
        added.EnsureSuccessStatusCode();
        var activities = await client.GetFromJsonAsync<JsonElement[]>($"{url}/activities/prioritized", ct);
        var activity = Assert.Single(activities!);
        Assert.Equal(2, activity.GetProperty("weeklyHours").GetArrayLength());
        var id = activity.GetProperty("id").GetGuid();
        var arrival = day.AddHours(11.5);
        var schedule = new ScheduleActivityRequest(id, arrival, ScheduleTravelMode.Walk);
        foreach (var time in new[] { arrival, day.AddDays(1).AddHours(10) })
        {
            using var rejected = await client.PostAsJsonAsync($"{url}/scheduled-activities", schedule with { StartTime = time }, ct);
            Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        }

        using var plan = await client.PostAsJsonAsync($"/api/Plan/{trip.Id}/generate",
            new GeneratePlanRequest(54, 25, arrival, 30, "Organizer"), ct);
        plan.EnsureSuccessStatusCode();
        var visits = await plan.Content.ReadFromJsonAsync<JsonElement[]>(ct);
        Assert.Equal(day.AddHours(13), Assert.Single(visits!).GetProperty("arrivalTime").GetDateTime());

        using var saved = await client.PostAsJsonAsync($"{url}/scheduled-activities",
            schedule with { StartTime = day.AddHours(16) }, ct);
        saved.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task AddActivity_RejectsOverlappingWeeklyHours()
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = await _factory.CreateLoggedInClientAsync(ct);
        var trip = await client.CreateTripAsync(ct);
        var request = new AddActivityRequest("Museum", "Activities", 54, 25, 1,
            WeeklyHours: [new(1, 540, 720), new(1, 700, 1020)]);
        using var response = await client.PostAsJsonAsync($"/api/trips/{trip.Id}/activities", request, ct);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static async Task<string> RegisterTestUserAsync(
        HttpClient client,
        CancellationToken cancellationToken)
    {
        var request = new
        {
            email = $"integration-{Guid.NewGuid():N}@example.com",
            displayName = "Integration Test User",
            password = "IntegrationTest123!"
        };

        using var response = await client.PostAsJsonAsync(
            "/api/Auth/register",
            request,
            cancellationToken);
        response.EnsureSuccessStatusCode();

        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(cancellationToken);
        Assert.NotNull(auth);

        return auth.Token;
    }
}