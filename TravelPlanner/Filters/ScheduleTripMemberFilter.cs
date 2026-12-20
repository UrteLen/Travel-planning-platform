using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TravelPlanner.Extensions;
using TravelPlanner.Data;

namespace TravelPlanner.Filters;

public sealed class ScheduleTripMemberFilter(TravelPlannerDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!context.HttpContext.User.TryGetUserId(out var userId))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        if (!context.ActionArguments.TryGetValue("tripId", out var value) || value is not Guid tripId)
        {
            context.Result = new BadRequestResult();
            return;
        }

        var isMember = await db.Trips.AnyAsync(
            trip => trip.Id == tripId && trip.Participants.Any(participant => participant.UserId == userId),
            context.HttpContext.RequestAborted);

        if (!isMember)
        {
            context.Result = new NotFoundResult();
            return;
        }

        await next();
    }
}
