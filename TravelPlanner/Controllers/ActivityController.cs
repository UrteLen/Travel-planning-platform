using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Extensions;
using TravelPlanner.Filters;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.Controllers;

[ApiController]
[Route("api/trips/{tripId}/activities")]
public class ActivityController : ControllerBase
{
    private readonly ITripActivityService _activityManagementService;

    public ActivityController(ITripActivityService activityManagementService)
    {
        _activityManagementService = activityManagementService;
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpPost]
    public async Task<IActionResult> AddAsync(
        Guid tripId,
        [FromBody] AddActivityRequest request)
    {
        try
        {
            var activity = await _activityManagementService.AddActivityAsync(
                tripId,
                request.Name,
                request.Category,
                request.Latitude,
                request.Longitude,
                request.DurationHours,
                request.EstimatedCost,
                request.Optional,
                request.OpeningTime,
                request.ClosingTime,
                request.WeeklyHours);

            if (activity is null)
            {
                return NotFound("Trip not found.");
            }

            return Ok(ActivityResponse.FromActivity(activity));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest("Activity duration is too large.");
        }
    }

    [Authorize]
    [HttpPut("{activityId:guid}")]
    public async Task<IActionResult> UpdateAsync(Guid tripId, Guid activityId, [FromBody] AddActivityRequest request)
    {
        if (!User.TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var activity = await _activityManagementService.UpdateActivityAsync(tripId, activityId, userId, request);
            return activity is null ? NotFound("Activity not found.") : Ok(ActivityResponse.FromActivity(activity));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest("Activity duration is too large.");
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [Authorize]
    [HttpDelete("{activityId:guid}")]
    public async Task<IActionResult> DeleteAsync(Guid tripId, Guid activityId)
    {
        if (!User.TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var deleted = await _activityManagementService.DeleteActivityAsync(tripId, activityId, userId);
        return deleted ? NoContent() : NotFound("Activity not found.");
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpPost("import")]
    public async Task<IActionResult> ImportAsync(
        Guid tripId,
        IFormFile file)
    {
        try
        {
            if (file.Length == 0)
            {
                return BadRequest("File is empty.");
            }

            await using Stream stream = file.OpenReadStream();

            var activities = await _activityManagementService
                .ImportActivitiesAsync(tripId, stream);

            if (activities is null)
            {
                return NotFound("Trip not found.");
            }

            return Ok(activities.Select(ActivityResponse.FromActivity).ToList());
        }
        catch (JsonException)
        {
            return BadRequest("Invalid JSON file.");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest("Activity duration is too large.");
        }
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpGet("prioritized")]
    public async Task<IActionResult> GetPrioritizedActivitiesAsync(Guid tripId)
    {
        var activities = await _activityManagementService.GetPrioritizedActivitiesAsync(tripId);

        if (activities is null)
        {
            return NotFound("Trip not found.");
        }

        return Ok(activities.Select(ActivityResponse.FromActivity).ToList());
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpGet("selected")]
    public async Task<IActionResult> GetSelectedActivitiesAsync(
        Guid tripId,
        [FromQuery] decimal? budget,
        [FromQuery] double? hours)
    {
        var (activities, validationError) =
            await _activityManagementService.GetSelectedActivitiesAsync(tripId, budget, hours);

        if (validationError is not null)
        {
            return BadRequest(validationError);
        }

        if (activities is null)
        {
            return NotFound("Trip not found.");
        }

        return Ok(activities.Select(ActivityResponse.FromActivity).ToList());
    }
}