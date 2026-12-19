using System.Net;
using System.Net.Http.Json;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Responses;

namespace TravelPlanner.Service;

public class GooglePlacesClient : IGooglePlacesClient
{
    private const string BaseUrl = "https://places.googleapis.com/v1/";

    private readonly HttpClient _httpClient;
    private readonly string? _apiKey;

    public GooglePlacesClient(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _apiKey = configuration["GooglePlaces:ApiKey"];
    }

    public async Task<IReadOnlyList<PlaceSuggestionResponse>> AutocompletePlacesAsync(
        string input,
        string? sessionToken,
        bool citiesOnly,
        CancellationToken cancellationToken)
    {
        var body = new
        {
            input,
            includedPrimaryTypes = citiesOnly ? new[] { "(cities)" } : Array.Empty<string>(),
            sessionToken
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "places:autocomplete")
        {
            Content = JsonContent.Create(body)
        };

        using var response = await SendAsync(request, null, cancellationToken);
        EnsureSuccess(response);

        var result = await ReadAsync<AutocompleteResponse>(response, cancellationToken);

        return (result.Suggestions ?? new())
            .Select(suggestion => suggestion.PlacePrediction)
            .Where(prediction => prediction?.PlaceId is not null && prediction.Text?.Text is not null)
            .Select(prediction => new PlaceSuggestionResponse(prediction!.PlaceId!, prediction.Text!.Text!))
            .ToList();
    }

    public async Task<PlaceLocationResponse> GetPlaceLocationAsync(
        string placeId,
        string? sessionToken,
        CancellationToken cancellationToken,
        bool includeHours = false)
    {
        var url = BaseUrl + "places/" + Uri.EscapeDataString(placeId);

        if (!string.IsNullOrWhiteSpace(sessionToken))
        {
            url += "?sessionToken=" + Uri.EscapeDataString(sessionToken);
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        var fields = includeHours ? "id,displayName,location,regularOpeningHours.periods" : "id,displayName,location";
        using var response = await SendAsync(request, fields, cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new PlaceNotFoundException(placeId);
        }

        EnsureSuccess(response);

        var place = await ReadAsync<PlaceDetails>(response, cancellationToken);

        if (place.Id is null || place.DisplayName?.Text is null || place.Location is null)
        {
            throw new PlaceNotFoundException(placeId);
        }

        return new PlaceLocationResponse(
            place.Id,
            place.DisplayName.Text,
            place.Location.Latitude,
            place.Location.Longitude,
            includeHours ? GetWeeklyHours(place.RegularOpeningHours) : null);
    }

    private static OpeningPeriod[]? GetWeeklyHours(GoogleHours? hours)
    {
        // Missing periods mean unknown hours. An empty list means closed all week.
        if (hours?.Periods is not { } periods) return null;

        var result = new List<OpeningPeriod>();
        foreach (var period in periods)
        {
            if (period.Open is not { IsValid: true } open) return null;
            if (period.Close is null && periods.Length == 1 && open.Day == 0 && open.Minutes == 0)
            {
                return Enumerable.Range(0, WeeklyHours.DaysPerWeek).Select(day => new OpeningPeriod(day, 0, WeeklyHours.MinutesPerDay)).ToArray();
            }

            if (period.Close is not { IsValid: true } close) return null;

            // Split overnight periods at local midnight, including Saturday to Sunday.
            var days = (close.Day - open.Day + WeeklyHours.DaysPerWeek) % WeeklyHours.DaysPerWeek;
            if (days == 0 && close.Minutes <= open.Minutes) return null;
            for (var offset = 0; offset <= days; offset++)
            {
                var start = offset == 0 ? open.Minutes : 0;
                var end = offset == days ? close.Minutes : WeeklyHours.MinutesPerDay;
                if (start < end) result.Add(new OpeningPeriod((open.Day + offset) % WeeklyHours.DaysPerWeek, start, end));
            }
        }

        return result.ToArray();
    }

    private const int MaxSearchPages = 2;

    public async Task<IReadOnlyList<RecommendationResponse>> SearchPlacesAsync(
        string textQuery,
        double latitude,
        double longitude,
        int radiusMeters,
        CancellationToken cancellationToken)
    {
        var places = new List<RecommendationResponse>();
        string? pageToken = null;

        for (var page = 0; page < MaxSearchPages; page++)
        {
            var result = await SearchPageAsync(
                textQuery,
                latitude,
                longitude,
                radiusMeters,
                pageToken,
                cancellationToken);

            places.AddRange((result.Places ?? new())
                .Where(place => place.Id is not null && place.DisplayName?.Text is not null && place.Location is not null)
                .Select(place => new RecommendationResponse(
                    place.Id!,
                    place.DisplayName!.Text!,
                    place.FormattedAddress ?? string.Empty,
                    place.Location!.Latitude,
                    place.Location.Longitude,
                    place.Rating,
                    place.UserRatingCount)));

            pageToken = result.NextPageToken;

            if (string.IsNullOrEmpty(pageToken))
            {
                break;
            }
        }

        return places.DistinctBy(place => place.PlaceId).ToList();
    }

    private async Task<SearchResponse> SearchPageAsync(
        string textQuery,
        double latitude,
        double longitude,
        int radiusMeters,
        string? pageToken,
        CancellationToken cancellationToken)
    {
        var body = new Dictionary<string, object>
        {
            ["textQuery"] = textQuery,
            ["pageSize"] = 20,
            ["locationBias"] = new
            {
                circle = new
                {
                    center = new { latitude, longitude },
                    radius = (double)radiusMeters
                }
            }
        };

        if (pageToken is not null)
        {
            body["pageToken"] = pageToken;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "places:searchText")
        {
            Content = JsonContent.Create(body)
        };

        const string fields =
            "nextPageToken,places.id,places.displayName,places.formattedAddress,places.location,places.rating,places.userRatingCount";

        using var response = await SendAsync(request, fields, cancellationToken);
        EnsureSuccess(response);

        return await ReadAsync<SearchResponse>(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string? fieldMask,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            throw new PlacesNotConfiguredException();
        }

        request.Headers.Add("X-Goog-Api-Key", _apiKey);

        if (fieldMask is not null)
        {
            request.Headers.Add("X-Goog-FieldMask", fieldMask);
        }

        try
        {
            return await _httpClient.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new PlacesProviderException("Could not reach Google Places.", ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new PlacesProviderException("Google Places did not answer in time.", ex);
        }
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new PlacesProviderException($"Google Places returned status {(int)response.StatusCode}.");
        }
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var result = await response.Content.ReadFromJsonAsync<T>(cancellationToken);

        return result ?? throw new PlacesProviderException("Google Places returned an empty answer.");
    }

    private sealed record LocalizedText(string? Text);

    private sealed record LatLng(double Latitude, double Longitude);

    private sealed record PlacePrediction(string? PlaceId, LocalizedText? Text);

    private sealed record Suggestion(PlacePrediction? PlacePrediction);

    private sealed record AutocompleteResponse(List<Suggestion>? Suggestions);

    private sealed record PlaceDetails(string? Id, LocalizedText? DisplayName, LatLng? Location, GoogleHours? RegularOpeningHours);
    private sealed record GoogleHours(GooglePeriod[]? Periods);
    private sealed record GooglePeriod(GooglePoint? Open, GooglePoint? Close);
    private sealed record GooglePoint(int Day, int Hour, int Minute)
    {
        public bool IsValid => Day is >= 0 and < WeeklyHours.DaysPerWeek && Hour is >= 0 and < 24 && Minute is >= 0 and < 60;
        public int Minutes => Hour * 60 + Minute;
    }

    private sealed record PlaceResult(
        string? Id,
        LocalizedText? DisplayName,
        string? FormattedAddress,
        LatLng? Location,
        double? Rating,
        int? UserRatingCount);

    private sealed record SearchResponse(List<PlaceResult>? Places, string? NextPageToken);
}