using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;

namespace TravelPlanner.Filters;

public sealed class VotingParticipantOwnerFilter(TravelPlannerDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!Guid.TryParse(context.HttpContext.User.FindFirst("sub")?.Value, out var userId))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        if (!context.ActionArguments.TryGetValue("tripId", out var tripValue) || tripValue is not Guid tripId ||
            !context.ActionArguments.TryGetValue("participantId", out var participantValue) ||
            participantValue is not Guid participantId)
        {
            context.Result = new BadRequestResult();
            return;
        }

        var isOwner = await db.Trips.AnyAsync(
            trip => trip.Id == tripId &&
                    trip.Participants.Any(p => p.Id == participantId && p.UserId == userId),
            context.HttpContext.RequestAborted);

        if (!isOwner)
        {
            context.Result = new NotFoundResult();
            return;
        }

        await next();
    }
}