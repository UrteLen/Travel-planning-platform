using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Exceptions;
using TravelPlanner.Extensions;
using TravelPlanner.Filters;
using TravelPlanner.Requests;
using TravelPlanner.Service;

namespace TravelPlanner.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PlanController : ControllerBase
{
    private readonly PlanService _planService;
    private readonly TripVersionService _versionService;

    public PlanController(
        PlanService planService,
        TripVersionService versionService)
    {
        _planService = planService;
        _versionService = versionService;
    }

    [Authorize]
    [HttpPost("{tripId}/generate")]
    public async Task<IActionResult> GenerateAsync(
        Guid tripId,
        [FromBody] GeneratePlanRequest request,
        CancellationToken cancellationToken)
    {
        if (!User.TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        try
        {
            var plan = await _planService.GeneratePlanAsync(tripId, userId, request, cancellationToken);
            return plan is null
                ? NotFound(new { error = "Trip not found" })
                : Ok(PlanService.ToResponseList(plan));
        }
        catch (RouteOutsideTripDatesException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (RouteInputsChangedException ex)
        {
            return Conflict(new { error = ex.Message });
        }
        catch (TravelTimeUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpGet("{tripId}")]
    public async Task<IActionResult> GetAsync(Guid tripId)
    {
        var plan = await _planService.GetPlanAsync(tripId);

        if (plan is null)
        {
            return NotFound(new { error = "Trip not found" });
        }

        return Ok(plan);
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpGet("{tripId}/history")]
    public async Task<IActionResult> HistoryAsync(Guid tripId)
    {
        var versions = await _versionService.GetHistoryAsync(tripId);

        if (versions is null)
        {
            return NotFound(new { error = "Trip not found" });
        }

        return Ok(versions);
    }

    [Authorize]
    [TypeFilter(typeof(ScheduleTripMemberFilter))]
    [HttpPost("{tripId}/restore/{versionNumber}")]
    public async Task<IActionResult> RestoreAsync(
        Guid tripId,
        int versionNumber,
        [FromQuery] string changedBy = "unknown")
    {
        var version = await _planService.RestoreVersionAsync(tripId, versionNumber, changedBy);

        if (version is null)
        {
            return NotFound(new { error = "Trip not found" });
        }

        return Ok(new
        {
            version.VersionNumber,
            version.Timestamp,
            version.ChangedBy,
            version.RestoredFromVersion
        });
    }
}