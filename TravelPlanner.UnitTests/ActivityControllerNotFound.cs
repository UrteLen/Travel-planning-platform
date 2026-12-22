using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ActivityControllerNotFoundTests
{
    private readonly ITripActivityService _service = Substitute.For<ITripActivityService>();
    private readonly Guid _userId = Guid.NewGuid();
    private readonly ActivityController _controller;

    public ActivityControllerNotFoundTests()
    {
        _controller = new ActivityController(_service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", _userId.ToString()) }))
                }
            }
        };
    }

    [Fact]
    public async Task AddAsync_WhenTheTripDoesNotExist_ReturnsNotFound()
    {
        _service.AddActivityAsync(
                Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<double>(), Arg.Any<double>(),
                Arg.Any<double>(), Arg.Any<decimal>(), Arg.Any<bool>(), Arg.Any<TimeSpan?>(), Arg.Any<TimeSpan?>(),
                Arg.Any<OpeningPeriod[]?>())
            .Returns((TripActivity?)null);

        var result = await _controller.AddAsync(Guid.NewGuid(), new AddActivityRequest("Museum", "Activities", 54, 25, 1));

        Assert.Equal("Trip not found.", Assert.IsType<NotFoundObjectResult>(result).Value);
    }

    [Fact]
    public async Task UpdateAsync_WhenTheActivityDoesNotExist_ReturnsNotFound()
    {
        _service.UpdateActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), _userId, Arg.Any<AddActivityRequest>())
            .Returns((TripActivity?)null);

        var result = await _controller.UpdateAsync(
            Guid.NewGuid(), Guid.NewGuid(), new AddActivityRequest("Museum", "Activities", 54, 25, 1));

        Assert.Equal("Activity not found.", Assert.IsType<NotFoundObjectResult>(result).Value);
    }

    [Fact]
    public async Task DeleteAsync_WhenTheActivityDoesNotExist_ReturnsNotFound()
    {
        _service.DeleteActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), _userId).Returns(false);

        var result = await _controller.DeleteAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal("Activity not found.", Assert.IsType<NotFoundObjectResult>(result).Value);
    }

    [Fact]
    public async Task DeleteAsync_WhenTheActivityIsDeleted_ReturnsNoContent()
    {
        _service.DeleteActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), _userId).Returns(true);

        var result = await _controller.DeleteAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task ImportAsync_WhenTheTripDoesNotExist_ReturnsNotFound()
    {
        _service.ImportActivitiesAsync(Arg.Any<Guid>(), Arg.Any<Stream>()).Returns((List<TripActivity>?)null);
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var file = new FormFile(stream, 0, stream.Length, "file", "activities.json");

        var result = await _controller.ImportAsync(Guid.NewGuid(), file);

        Assert.Equal("Trip not found.", Assert.IsType<NotFoundObjectResult>(result).Value);
    }
}