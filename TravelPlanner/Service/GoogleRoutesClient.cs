using TravelPlanner.Enums;
using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;

namespace TravelPlanner.Service;

public sealed class GoogleRoutesClient : ITravelTimeEstimator
{
    private static readonly Uri RoutesEndpoint = new("https://routes.googleapis.com/directions/v2:computeRoutes");
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public GoogleRoutesClient(HttpClient httpClient, string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        _httpClient = httpClient;
        _apiKey = apiKey;
    }

    async Task<TimeSpan> ITravelTimeEstimator.EstimateAsync(
        GeoLocation origin,
        GeoLocation destination,
        ScheduleTravelMode travelMode,
        DateTime departureTime,
        TimeZoneInfo? timeZone,
        CancellationToken cancellationToken)
    {
        if (origin.Equals(destination))
        {
            return TimeSpan.Zero;
        }

        try
        {
            return await GetDurationAsync(origin, destination, travelMode, departureTime, cancellationToken, timeZone);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException
            || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new TravelTimeUnavailableException(ex);
        }
    }

    public async Task<TimeSpan> GetDurationAsync(
        GeoLocation origin,
        GeoLocation destination,
        ScheduleTravelMode travelMode,
        DateTime departureTime,
        CancellationToken cancellationToken = default,
        TimeZoneInfo? timeZone = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, RoutesEndpoint)
        {
            Content = JsonContent.Create(new
            {
                origin = new { location = new { latLng = origin } },
                destination = new { location = new { latLng = destination } },
                departureTime = travelMode == ScheduleTravelMode.Transit
                    ? TimeZoneInfo.ConvertTimeToUtc(
                        DateTime.SpecifyKind(departureTime, DateTimeKind.Unspecified), timeZone ?? throw new ArgumentException("Transit requires a local time zone.", nameof(timeZone))).ToString("O", CultureInfo.InvariantCulture)
                    : null,
                travelMode = travelMode switch
                {
                    ScheduleTravelMode.Walk => "WALK",
                    ScheduleTravelMode.Drive => "DRIVE",
                    ScheduleTravelMode.Transit => "TRANSIT",
                    _ => throw new ArgumentOutOfRangeException(nameof(travelMode))
                }
            }, options: new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            })
        };
        request.Headers.Add("X-Goog-Api-Key", _apiKey);
        request.Headers.Add("X-Goog-FieldMask", "routes.duration");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<RoutesResponse>(cancellationToken);
        var duration = result?.Routes?.FirstOrDefault()?.Duration;
        if (duration is null
            || !duration.EndsWith('s')
            || !decimal.TryParse(duration.AsSpan(0, duration.Length - 1), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var seconds)
            || seconds < 0
            || seconds > TimeSpan.MaxValue.Ticks / (decimal)TimeSpan.TicksPerSecond)
        {
            throw new InvalidDataException("Google Routes did not return a valid travel duration.");
        }

        return TimeSpan.FromTicks((long)Math.Ceiling(seconds * TimeSpan.TicksPerSecond));
    }

    private sealed record RoutesResponse(List<Route>? Routes);

    private sealed record Route(string? Duration);
}
