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

public class VotingParticipantOwnerFilterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private readonly TravelPlannerDbContext _db = TestDb.Create();
    private readonly Guid _userId = Guid.NewGuid();

    private static ClaimsPrincipal UserWithSub(string sub) =>
        new(new ClaimsIdentity(new[] { new Claim("sub", sub) }, "test"));

    private async Task<(bool Called, ActionExecutingContext Context)> RunAsync(
        ClaimsPrincipal user, Dictionary<string, object?> arguments)
    {
        var httpContext = new DefaultHttpContext { User = user, RequestAborted = Token };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), arguments, new object());
        var called = false;

        await new VotingParticipantOwnerFilter(_db).OnActionExecutionAsync(context, () =>
        {
            called = true;
            return Task.FromResult(new ActionExecutedContext(context, new List<IFilterMetadata>(), new object()));
        });

        return (called, context);
    }

    private async Task<(Guid TripId, Guid ParticipantId)> SeedTripAsync(Guid participantUserId)
    {
        var trip = new Trip { Name = "Rome", InviteCode = Guid.NewGuid().ToString("N")[..6] };
        var participant = new Participant { Name = "Urte", UserId = participantUserId };
        trip.Participants.Add(participant);
        _db.Trips.Add(trip);
        await _db.SaveChangesAsync(Token);
        return (trip.Id, participant.Id);
    }

    private async Task AssertBadRequestAsync(Dictionary<string, object?> arguments)
    {
        var (called, context) = await RunAsync(UserWithSub(_userId.ToString()), arguments);

        Assert.False(called);
        Assert.IsType<BadRequestResult>(context.Result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public async Task WhenTheUserIdClaimIsMissingOrInvalid_ReturnsUnauthorized(string? sub)
    {
        var user = sub is null ? new ClaimsPrincipal(new ClaimsIdentity()) : UserWithSub(sub);

        var (called, context) = await RunAsync(user, new Dictionary<string, object?>
        {
            ["tripId"] = Guid.NewGuid(),
            ["participantId"] = Guid.NewGuid()
        });

        Assert.False(called);
        Assert.IsType<UnauthorizedResult>(context.Result);
    }

    [Fact]
    public Task WhenTripIdIsMissing_ReturnsBadRequest() =>
        AssertBadRequestAsync(new() { ["participantId"] = Guid.NewGuid() });

    [Fact]
    public Task WhenTripIdIsNotAGuid_ReturnsBadRequest() =>
        AssertBadRequestAsync(new() { ["tripId"] = "x", ["participantId"] = Guid.NewGuid() });

    [Fact]
    public Task WhenParticipantIdIsMissing_ReturnsBadRequest() =>
        AssertBadRequestAsync(new() { ["tripId"] = Guid.NewGuid() });

    [Fact]
    public Task WhenParticipantIdIsNotAGuid_ReturnsBadRequest() =>
        AssertBadRequestAsync(new() { ["tripId"] = Guid.NewGuid(), ["participantId"] = "x" });

    [Fact]
    public async Task WhenTheParticipantBelongsToSomeoneElse_ReturnsNotFound()
    {
        var (tripId, participantId) = await SeedTripAsync(Guid.NewGuid());

        var (called, context) = await RunAsync(UserWithSub(_userId.ToString()),
            new Dictionary<string, object?> { ["tripId"] = tripId, ["participantId"] = participantId });

        Assert.False(called);
        Assert.IsType<NotFoundResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheParticipantIsInAnotherTrip_ReturnsNotFound()
    {
        var (_, participantId) = await SeedTripAsync(_userId);
        var (otherTripId, _) = await SeedTripAsync(Guid.NewGuid());

        var (called, context) = await RunAsync(UserWithSub(_userId.ToString()),
            new Dictionary<string, object?> { ["tripId"] = otherTripId, ["participantId"] = participantId });

        Assert.False(called);
        Assert.IsType<NotFoundResult>(context.Result);
    }

    [Fact]
    public async Task WhenTheUserOwnsTheParticipant_RunsTheAction()
    {
        var (tripId, participantId) = await SeedTripAsync(_userId);

        var (called, context) = await RunAsync(UserWithSub(_userId.ToString()),
            new Dictionary<string, object?> { ["tripId"] = tripId, ["participantId"] = participantId });

        Assert.True(called);
        Assert.Null(context.Result);
    }
}