using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using TravelPlanner.Data;
using TravelPlanner.Filters;
using TravelPlanner.Models;

namespace TravelPlanner.UnitTests;

public class ScheduleTripMemberFilterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly TravelPlannerDbContext _db = TestDb.Create();
    private readonly Guid _userId = Guid.NewGuid();

    private static ClaimsPrincipal UserWithId(Guid id) =>
        new(new ClaimsIdentity(new[] { new Claim("sub", id.ToString()) }, "test"));

    private static ActionExecutingContext CreateContext(ClaimsPrincipal user, Dictionary<string, object?> arguments)
    {
        var httpContext = new DefaultHttpContext { User = user, RequestAborted = TestContext.Current.CancellationToken };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments, new object());
    }

    private async Task<(bool Called, ActionExecutingContext Context)> RunAsync(
        ClaimsPrincipal user, Dictionary<string, object?> arguments)
    {
        var context = CreateContext(user, arguments);
        var called = false;
        await new ScheduleTripMemberFilter(_db).OnActionExecutionAsync(context, () =>
        {
            called = true;
            return Task.FromResult(new ActionExecutedContext(context, new List<IFilterMetadata>(), new object()));
        });
        return (called, context);
    }

    private async Task<Guid> SeedTripWithMemberAsync(Guid memberUserId)
    {
        var trip = new Trip { Name = "Rome", InviteCode = "ABC123" };
        trip.Participants.Add(new Participant { Name = "Urte", UserId = memberUserId });
        _db.Trips.Add(trip);
        await _db.SaveChangesAsync(Token);
        return trip.Id;
    }

    [Fact]
    public async Task WhenTheUserHasNoIdClaim_ReturnsUnauthorized()
    {
        var (called, context) = await RunAsync(new ClaimsPrincipal(new ClaimsIdentity()),
            new Dictionary<string, object?> { ["tripId"] = Guid.NewGuid() });

        Assert.False(called);
        Assert.IsType<UnauthorizedResult>(context.Result);
    }

    [Fact]
    public async Task WhenThereIsNoTripIdArgument_ReturnsBadRequest()
    {
        var (called, context) = await RunAsync(UserWithId(_userId), new Dictionary<string, object?>());

        Assert.False(called);
        Assert.IsType<BadRequestResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheTripIdIsNotAGuid_ReturnsBadRequest()
    {
        var (called, context) = await RunAsync(UserWithId(_userId),
            new Dictionary<string, object?> { ["tripId"] = "not-a-guid" });

        Assert.False(called);
        Assert.IsType<BadRequestResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheUserIsNotAMember_ReturnsNotFound()
    {
        var tripId = await SeedTripWithMemberAsync(Guid.NewGuid());

        var (called, context) = await RunAsync(UserWithId(_userId),
            new Dictionary<string, object?> { ["tripId"] = tripId });

        Assert.False(called);
        Assert.IsType<NotFoundResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheUserIsAMember_RunsTheAction()
    {
        var tripId = await SeedTripWithMemberAsync(_userId);

        var (called, context) = await RunAsync(UserWithId(_userId),
            new Dictionary<string, object?> { ["tripId"] = tripId });

        Assert.True(called);
        Assert.Null(context.Result);
    }
}