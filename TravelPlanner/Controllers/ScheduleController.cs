using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Exceptions;
using TravelPlanner.Filters;
using TravelPlanner.Requests;
using TravelPlanner.Service;

namespace TravelPlanner.Controllers;

[ApiController]
[Route("api/trips/{tripId}/scheduled-activities")]
public class ScheduleController : ControllerBase
{
    private readonly IActivityScheduleService _activityManagementService;

    public ScheduleController(IActivityScheduleService activityManagementService)
    {
        _activityManagementService = activityManagementService;
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpPost]
    public async Task<IActionResult> ScheduleActivityAsync(
        Guid tripId,
        [FromBody] ScheduleActivityRequest request)
    {
        try
        {
            var scheduledActivity = await _activityManagementService.ScheduleActivityAsync(
                tripId,
                request.ActivityId,
                request.StartTime,
                request.TravelMode);

            return Ok(scheduledActivity);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TravelTimeUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest(
                "Travel time is too large. Check the activity locations.");
        }
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpPost("apply-route/{firstVisitId:guid}")]
    public async Task<IActionResult> ApplyRouteAsync(Guid tripId, Guid firstVisitId, CancellationToken cancellationToken)
    {
        try
        {
            var added = await _activityManagementService.ApplyRouteAsync(tripId, firstVisitId, cancellationToken);
            return Ok(new { added });
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
        catch (TravelTimeUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest("Travel time is too large. Check the activity locations.");
        }
    }

    [Authorize]
    [HttpPost("travel-time-preview")]
    public async Task<IActionResult> PreviewTravelTimeAsync(Guid tripId, [FromBody] TravelTimePreviewRequest request)
    {
        if (!Guid.TryParse(User.FindFirst("sub")?.Value, out var userId))
        {
            return Unauthorized();
        }

        try
        {
            return Ok(await _activityManagementService.PreviewTravelTimeAsync(
                tripId, userId, request.ActivityId, request.StartTime, request.TravelMode, request.ScheduledActivityId,
                HttpContext.RequestAborted));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest("Activity duration or date is too large.");
        }
        catch (TravelTimeUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message);
        }
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpGet]
    public async Task<IActionResult> GetDailyScheduleAsync(
        Guid tripId,
        [FromQuery] DateTime? date)
    {
        var scheduledActivities = await _activityManagementService.GetScheduleAsync(tripId, date);

        if (scheduledActivities is null)
        {
            return NotFound();
        }

        return Ok(scheduledActivities);
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpDelete("{scheduledActivityId}")]
    public async Task<IActionResult> RemoveScheduledActivityAsync(
        Guid tripId,
        Guid scheduledActivityId)
    {
        try
        {
            await _activityManagementService.RemoveScheduledActivityAsync(
                tripId, scheduledActivityId);

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpPut("{scheduledActivityId}")]
    public async Task<IActionResult> UpdateScheduledActivityAsync(
        Guid tripId,
        Guid scheduledActivityId,
        [FromBody] UpdateScheduledActivityRequest request)
    {
        try
        {
            var scheduledActivity = await _activityManagementService.UpdateScheduledActivityAsync(
                tripId,
                scheduledActivityId,
                request.StartTime,
                request.TravelMode);

            return Ok(scheduledActivity);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (TravelTimeUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message);
        }
        catch (OverflowException)
        {
            return BadRequest(
                "Travel time is too large. Check the activity locations.");
        }
    }
}
