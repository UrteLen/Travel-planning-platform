using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Enums;
using TravelPlanner.Service;

namespace TravelPlanner.Controllers;

[ApiController]
[Authorize]
[Route("api/recommendations")]
public class RecommendationsController : ControllerBase
{
    private readonly IRecommendationService _recommendationService;

    public RecommendationsController(IRecommendationService recommendationService)
    {
        _recommendationService = recommendationService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAsync(
        [FromQuery] double? latitude,
        [FromQuery] double? longitude,
        [FromQuery] RecommendationCategory? category,
        CancellationToken cancellationToken)
    {
        if (latitude is null || longitude is null || category is null)
        {
            return BadRequest(new { error = "Latitude, longitude and category are required" });
        }

        try
        {
            var places = await _recommendationService.GetRecommendationsAsync(
                latitude.Value,
                longitude.Value,
                category.Value,
                cancellationToken);

            return Ok(places);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("cities")]
    public async Task<IActionResult> SearchCitiesAsync(
        [FromQuery] string? text,
        [FromQuery] string? sessionToken,
        CancellationToken cancellationToken)
    {
        var suggestions = await _recommendationService.SearchPlacesAsync(text, sessionToken, citiesOnly: true, cancellationToken);

        return Ok(suggestions);
    }

    [HttpGet("places")]
    public async Task<IActionResult> SearchPlacesAsync(
        [FromQuery] string? text,
        [FromQuery] string? sessionToken,
        CancellationToken cancellationToken)
    {
        var suggestions = await _recommendationService.SearchPlacesAsync(text, sessionToken, citiesOnly: false, cancellationToken);

        return Ok(suggestions);
    }

    [HttpGet("places/{placeId}")]
    [HttpGet("cities/{placeId}")]
    public async Task<IActionResult> GetPlaceAsync(
        string placeId,
        [FromQuery] string? sessionToken,
        CancellationToken cancellationToken,
        bool includeHours = false)
    {
        try
        {
            var location = await _recommendationService.GetPlaceLocationAsync(placeId, sessionToken, cancellationToken, includeHours);

            return Ok(location);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}