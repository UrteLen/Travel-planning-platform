using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Enums;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ScheduleControllerErrorTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 10, 0, 0);

    private readonly IActivityScheduleService _service = Substitute.For<IActivityScheduleService>();
    private readonly Guid _userId = Guid.NewGuid();

    private ScheduleController ControllerFor(ClaimsPrincipal? user = null) =>
        new(_service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = user ?? new ClaimsPrincipal(
                        new ClaimsIdentity(new[] { new Claim("sub", _userId.ToString()) }, "test"))
                }
            }
        };

    [Fact]
    public async Task ScheduleActivityAsync_WhenTravelTimeIsUnavailable_Returns503()
    {
        _service.ScheduleActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<ScheduleTravelMode>())
            .Returns(Task.FromException<ScheduledActivity>(new TravelTimeUnavailableException()));
        var request = new ScheduleActivityRequest(Guid.NewGuid(), Start, ScheduleTravelMode.Transit);

        var result = await ControllerFor().ScheduleActivityAsync(Guid.NewGuid(), request);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task UpdateScheduledActivityAsync_WhenTravelTimeIsUnavailable_Returns503()
    {
        _service.UpdateScheduledActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<ScheduleTravelMode>())
            .Returns(Task.FromException<ScheduledActivity>(new TravelTimeUnavailableException()));
        var request = new UpdateScheduledActivityRequest(Start, ScheduleTravelMode.Transit);

        var result = await ControllerFor().UpdateScheduledActivityAsync(Guid.NewGuid(), Guid.NewGuid(), request);

        Assert.Equal(StatusCodes.Status503ServiceUnavailable, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    [Fact]
    public async Task PreviewTravelTimeAsync_WithoutAUserIdClaim_ReturnsUnauthorizedWithoutCallingTheService()
    {
        var request = new TravelTimePreviewRequest(Guid.NewGuid(), Start, ScheduleTravelMode.Walk, null);

        var result = await ControllerFor(new ClaimsPrincipal(new ClaimsIdentity()))
            .PreviewTravelTimeAsync(Guid.NewGuid(), request);

        Assert.IsType<UnauthorizedResult>(result);
        await _service.DidNotReceiveWithAnyArgs()
            .PreviewTravelTimeAsync(default, default, default, default, default, default, default);
    }

    [Theory]
    [InlineData(false, "Choose a supported travel mode.")]
    [InlineData(true, "Activity duration or date is too large.")]
    public async Task PreviewTravelTimeAsync_WhenInputIsRejected_ReturnsBadRequest(bool overflow, string expectedMessage)
    {
        Exception failure = overflow ? new OverflowException() : new ArgumentException(expectedMessage);
        _service.PreviewTravelTimeAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(),
                Arg.Any<ScheduleTravelMode>(), Arg.Any<Guid?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<TravelTimePreviewResponse>(failure));
        var request = new TravelTimePreviewRequest(Guid.NewGuid(), Start, ScheduleTravelMode.Walk, null);

        var result = await ControllerFor().PreviewTravelTimeAsync(Guid.NewGuid(), request);

        Assert.Equal(expectedMessage, Assert.IsType<BadRequestObjectResult>(result).Value);
    }
}