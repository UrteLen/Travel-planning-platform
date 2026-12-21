using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using TravelPlanner.Data;

namespace TravelPlanner.Filters;

public sealed class TripCodeMemberFilter(TravelPlannerDbContext db) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!Guid.TryParse(context.HttpContext.User.FindFirst("sub")?.Value, out var userId))
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var tripCode = FindTripCode(context.ActionArguments);
        if (tripCode is null)
        {
            context.Result = new BadRequestResult();
            return;
        }

        var isMember = await db.Trips.AnyAsync(
            trip => trip.InviteCode == tripCode &&
                    trip.Participants.Any(participant => participant.UserId == userId),
            context.HttpContext.RequestAborted);

        if (!isMember)
        {
            context.Result = new NotFoundResult();
            return;
        }

        await next();
    }

    private static string? FindTripCode(IDictionary<string, object?> arguments)
    {
        foreach (var argument in arguments)
        {
            if (argument.Key == "tripCode" && argument.Value is string code)
            {
                return code;
            }

            var property = argument.Value?.GetType().GetProperty("TripCode");
            if (property?.GetValue(argument.Value) is string bodyCode)
            {
                return bodyCode;
            }
        }

        return null;
    }
}