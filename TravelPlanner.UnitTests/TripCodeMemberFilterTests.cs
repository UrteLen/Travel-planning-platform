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

public class TripCodeMemberFilterTests
{
    private const string Code = "ABC123";
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly TravelPlannerDbContext _db = TestDb.Create();
    private readonly Guid _userId = Guid.NewGuid();

    private sealed record Body(string? TripCode);

    private static ClaimsPrincipal UserWithId(Guid id) =>
        new(new ClaimsIdentity(new[] { new Claim("sub", id.ToString()) }, "test"));

    private async Task<(bool Called, ActionExecutingContext Context)> RunAsync(
        ClaimsPrincipal user, Dictionary<string, object?> arguments)
    {
        var httpContext = new DefaultHttpContext { User = user, RequestAborted = Token };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments, new object());
        var called = false;

        await new TripCodeMemberFilter(_db).OnActionExecutionAsync(context, () =>
        {
            called = true;
            return Task.FromResult(new ActionExecutedContext(context, new List<IFilterMetadata>(), new object()));
        });

        return (called, context);
    }

    private async Task SeedTripWithMemberAsync(Guid memberUserId)
    {
        var trip = new Trip { Name = "Rome", InviteCode = Code };
        trip.Participants.Add(new Participant { Name = "Urte", UserId = memberUserId });
        _db.Trips.Add(trip);
        await _db.SaveChangesAsync(Token);
    }

    [Fact]
    public async Task WhenTheUserHasNoIdClaim_ReturnsUnauthorized()
    {
        var (called, context) = await RunAsync(new ClaimsPrincipal(new ClaimsIdentity()),
            new Dictionary<string, object?> { ["tripCode"] = Code });

        Assert.False(called);
        Assert.IsType<UnauthorizedResult>(context.Result);
    }

    [Fact]
    public async Task WhenThereAreNoArguments_ReturnsBadRequest()
    {
        var (called, context) = await RunAsync(UserWithId(_userId), new Dictionary<string, object?>());

        Assert.False(called);
        Assert.IsType<BadRequestResult>(context.Result);
    }

    [Fact]
    public async Task WhenNoArgumentCarriesATripCode_ReturnsBadRequest()
    {
        var arguments = new Dictionary<string, object?>
        {
            ["tripCode"] = 5,                 // right name, but not a string
            ["nothing"] = null,               // null value
            ["body"] = new Body(null)         // has a TripCode property, but it is empty
        };

        var (called, context) = await RunAsync(UserWithId(_userId), arguments);

        Assert.False(called);
        Assert.IsType<BadRequestResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheUserIsNotAMember_ReturnsNotFound()
    {
        await SeedTripWithMemberAsync(Guid.NewGuid());

        var (called, context) = await RunAsync(UserWithId(_userId),
            new Dictionary<string, object?> { ["tripCode"] = Code });

        Assert.False(called);
        Assert.IsType<NotFoundResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheCodeIsAnArgumentAndTheUserIsAMember_RunsTheAction()
    {
        await SeedTripWithMemberAsync(_userId);

        var (called, context) = await RunAsync(UserWithId(_userId),
            new Dictionary<string, object?> { ["tripCode"] = Code });

        Assert.True(called);
        Assert.Null(context.Result);
    }

    [Fact]
    public async Task WhenTheCodeIsInsideTheRequestBodyAndTheUserIsAMember_RunsTheAction()
    {
        await SeedTripWithMemberAsync(_userId);

        var (called, context) = await RunAsync(UserWithId(_userId),
            new Dictionary<string, object?> { ["request"] = new Body(Code) });

        Assert.True(called);
        Assert.Null(context.Result);
    }
}