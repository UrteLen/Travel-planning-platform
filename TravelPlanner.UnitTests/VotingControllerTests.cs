using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Enums;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class VotingControllerTests
{
    [Fact]
    public async Task VoteAsync_WhenVoteTypeIsMissing_ReturnsBadRequest()
    {
        var service = Substitute.For<IActivityVotingService>();
        var controller = new VotingController(service);

        var result = await controller.VoteAsync(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new VoteRequest(null));

        Assert.Equal("Vote type is required.", Assert.IsType<BadRequestObjectResult>(result).Value);
        await service.DidNotReceiveWithAnyArgs().VoteAsync(default, default, default, default);
    }

    [Fact]
    public async Task VoteAsync_WhenVoteIsRecorded_ReturnsOk()
    {
        var tripId = Guid.NewGuid();
        var activityId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        var service = Substitute.For<IActivityVotingService>();
        service.VoteAsync(tripId, participantId, activityId, VoteType.Upvote)
            .Returns(Task.CompletedTask);

        var result = await new VotingController(service).VoteAsync(
            tripId, activityId, participantId, new VoteRequest(VoteType.Upvote));

        Assert.IsType<OkResult>(result);
        await service.Received(1).VoteAsync(tripId, participantId, activityId, VoteType.Upvote);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VoteAsync_WhenServiceRejectsVote_ReturnsExpectedError(bool missing)
    {
        const string message = "Vote could not be recorded.";
        Exception failure = missing ? new KeyNotFoundException(message) : new ArgumentException(message);
        var service = Substitute.For<IActivityVotingService>();
        service.VoteAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), VoteType.Upvote)
            .Returns(Task.FromException(failure));
        var controller = new VotingController(service);

        var result = await controller.VoteAsync(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new VoteRequest(VoteType.Upvote));

        var response = missing
            ? (ObjectResult)Assert.IsType<NotFoundObjectResult>(result)
            : Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal(message, response.Value);
    }

    [Fact]
    public async Task GetVoteResultsAsync_WhenFound_ReturnsResults()
    {
        var votes = new VoteResultsResponse(2, 1, VoteType.Upvote);
        var service = Substitute.For<IActivityVotingService>();
        service.GetVoteResultsAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid?>())
            .Returns(((VoteResultsResponse?)votes, (string?)null));
        var controller = new VotingController(service);

        var result = await controller.GetVoteResultsAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(votes, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Fact]
    public async Task GetVoteResultsAsync_WhenMissing_ReturnsNotFound()
    {
        const string message = "Activity not found.";
        var service = Substitute.For<IActivityVotingService>();
        service.GetVoteResultsAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), null)
            .Returns(((VoteResultsResponse?)null, (string?)message));
        var controller = new VotingController(service);

        var result = await controller.GetVoteResultsAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(message, Assert.IsType<NotFoundObjectResult>(result).Value);
    }

    [Fact]
    public async Task RemoveVoteAsync_WhenRemoved_ReturnsNoContent()
    {
        var tripId = Guid.NewGuid();
        var activityId = Guid.NewGuid();
        var participantId = Guid.NewGuid();
        var service = Substitute.For<IActivityVotingService>();
        service.RemoveVoteAsync(tripId, participantId, activityId)
            .Returns(Task.CompletedTask);

        var result = await new VotingController(service).RemoveVoteAsync(
            tripId, activityId, participantId);

        Assert.IsType<NoContentResult>(result);
        await service.Received(1).RemoveVoteAsync(tripId, participantId, activityId);
    }

    [Fact]
    public async Task RemoveVoteAsync_WhenActivityIsMissing_ReturnsNotFound()
    {
        const string message = "Activity not found.";
        var service = Substitute.For<IActivityVotingService>();
        service.RemoveVoteAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>())
            .Returns(Task.FromException(new KeyNotFoundException(message)));
        var controller = new VotingController(service);

        var result = await controller.RemoveVoteAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(message, Assert.IsType<NotFoundObjectResult>(result).Value);
    }
}
