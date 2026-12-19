using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ScheduleControllerTests
{
    [Fact]
    public async Task ScheduleActivityAsync_WhenServiceReportsOverlap_ReturnsConflict()
    {
        const string message = "Activities overlap.";
        var tripId = Guid.NewGuid();
        var activityId = Guid.NewGuid();
        var startTime = new DateTime(2026, 12, 1, 10, 0, 0);
        const ScheduleTravelMode travelMode = ScheduleTravelMode.Drive;
        var request = new ScheduleActivityRequest(activityId, startTime, travelMode);
        var service = Substitute.For<IActivityScheduleService>();
        service.ScheduleActivityAsync(tripId, activityId, startTime, travelMode)
            .Returns(Task.FromException<ScheduledActivity>(new InvalidOperationException(message)));
        var controller = new ScheduleController(service);

        var result = await controller.ScheduleActivityAsync(tripId, request);

        Assert.Equal(message, Assert.IsType<ConflictObjectResult>(result).Value);
        await service.Received(1).ScheduleActivityAsync(tripId, activityId, startTime, travelMode);
    }

    [Fact]
    public async Task ScheduleActivityAsync_WhenActivityIsMissing_ReturnsNotFound()
    {
        var service = Substitute.For<IActivityScheduleService>();
        service.ScheduleActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<ScheduleTravelMode>())
            .Returns(Task.FromException<ScheduledActivity>(new KeyNotFoundException()));
        var controller = new ScheduleController(service);
        var request = new ScheduleActivityRequest(Guid.NewGuid(), new DateTime(2026, 12, 1), ScheduleTravelMode.Drive);

        var result = await controller.ScheduleActivityAsync(Guid.NewGuid(), request);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task ScheduleActivityAsync_WhenCreated_ReturnsScheduledActivity()
    {
        var scheduled = CreateScheduledActivity();
        var service = Substitute.For<IActivityScheduleService>();
        service.ScheduleActivityAsync(Arg.Any<Guid>(), scheduled.Activity.Id, scheduled.StartTime, ScheduleTravelMode.Drive)
            .Returns(scheduled);
        var request = new ScheduleActivityRequest(scheduled.Activity.Id, scheduled.StartTime, ScheduleTravelMode.Drive);

        var result = await new ScheduleController(service).ScheduleActivityAsync(Guid.NewGuid(), request);

        Assert.Same(scheduled, Assert.IsType<OkObjectResult>(result).Value);
    }

    [Theory]
    [InlineData(false, "Choose a supported travel mode.")]
    [InlineData(true, "Travel time is too large. Check the activity locations.")]
    public async Task ScheduleActivityAsync_WhenTravelInputIsRejected_ReturnsBadRequest(
        bool overflow,
        string expectedMessage)
    {
        Exception failure = overflow ? new OverflowException() : new ArgumentException(expectedMessage);
        var service = Substitute.For<IActivityScheduleService>();
        service.ScheduleActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<ScheduleTravelMode>())
            .Returns(Task.FromException<ScheduledActivity>(failure));
        var request = new ScheduleActivityRequest(Guid.NewGuid(), new DateTime(2026, 12, 1), ScheduleTravelMode.Walk);

        var result = await new ScheduleController(service).ScheduleActivityAsync(Guid.NewGuid(), request);

        Assert.Equal(expectedMessage, Assert.IsType<BadRequestObjectResult>(result).Value);
    }

    [Fact]
    public async Task GetDailyScheduleAsync_WhenTripExists_ReturnsScheduleAndPassesRequestedDate()
    {
        var tripId = Guid.NewGuid();
        var scheduled = CreateScheduledActivity();
        var date = scheduled.StartTime.Date;
        var schedule = new List<ScheduledActivity> { scheduled };
        var service = Substitute.For<IActivityScheduleService>();
        service.GetScheduleAsync(tripId, date).Returns(schedule);

        var result = await new ScheduleController(service).GetDailyScheduleAsync(tripId, date);

        Assert.Same(schedule, Assert.IsType<OkObjectResult>(result).Value);
        await service.Received(1).GetScheduleAsync(tripId, date);
    }

    [Fact]
    public async Task GetDailyScheduleAsync_WhenTripIsMissing_ReturnsNotFound()
    {
        var tripId = Guid.NewGuid();
        var service = Substitute.For<IActivityScheduleService>();
        service.GetScheduleAsync(tripId, null).Returns((List<ScheduledActivity>?)null);

        var result = await new ScheduleController(service).GetDailyScheduleAsync(tripId, null);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task RemoveScheduledActivityAsync_WhenRemoved_ReturnsNoContent()
    {
        var tripId = Guid.NewGuid();
        var scheduledId = Guid.NewGuid();
        var service = Substitute.For<IActivityScheduleService>();
        service.RemoveScheduledActivityAsync(tripId, scheduledId).Returns(Task.CompletedTask);

        var result = await new ScheduleController(service).RemoveScheduledActivityAsync(tripId, scheduledId);

        Assert.IsType<NoContentResult>(result);
        await service.Received(1).RemoveScheduledActivityAsync(tripId, scheduledId);
    }

    [Fact]
    public async Task RemoveScheduledActivityAsync_WhenEntryIsMissing_ReturnsNotFound()
    {
        const string message = "Scheduled activity not found.";
        var service = Substitute.For<IActivityScheduleService>();
        service.RemoveScheduledActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>())
            .Returns(Task.FromException(new KeyNotFoundException(message)));

        var result = await new ScheduleController(service)
            .RemoveScheduledActivityAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.Equal(message, Assert.IsType<NotFoundObjectResult>(result).Value);
    }

    [Fact]
    public async Task UpdateScheduledActivityAsync_WhenUpdated_ReturnsEntryAndPassesNewTime()
    {
        var tripId = Guid.NewGuid();
        var scheduled = CreateScheduledActivity();
        var service = Substitute.For<IActivityScheduleService>();
        service.UpdateScheduledActivityAsync(Arg.Any<Guid>(), scheduled.Id, scheduled.StartTime, ScheduleTravelMode.Drive)
            .Returns(scheduled);
        var request = new UpdateScheduledActivityRequest(scheduled.StartTime, ScheduleTravelMode.Drive);

        var result = await new ScheduleController(service)
            .UpdateScheduledActivityAsync(tripId, scheduled.Id, request);

        Assert.Same(scheduled, Assert.IsType<OkObjectResult>(result).Value);
        await service.Received(1).UpdateScheduledActivityAsync(tripId, scheduled.Id, scheduled.StartTime, ScheduleTravelMode.Drive);
    }

    [Theory]
    [InlineData(typeof(KeyNotFoundException), typeof(NotFoundObjectResult))]
    [InlineData(typeof(InvalidOperationException), typeof(ConflictObjectResult))]
    [InlineData(typeof(ArgumentException), typeof(BadRequestObjectResult))]
    [InlineData(typeof(OverflowException), typeof(BadRequestObjectResult))]
    public async Task UpdateScheduledActivityAsync_WhenServiceRejectsUpdate_ReturnsExpectedResult(
        Type exceptionType,
        Type expectedResultType)
    {
        var failure = Assert.IsAssignableFrom<Exception>(Activator.CreateInstance(exceptionType));
        var service = Substitute.For<IActivityScheduleService>();
        service.UpdateScheduledActivityAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTime>(), Arg.Any<ScheduleTravelMode>())
            .Returns(Task.FromException<ScheduledActivity>(failure));
        var request = new UpdateScheduledActivityRequest(new DateTime(2026, 12, 1), ScheduleTravelMode.Drive);

        var result = await new ScheduleController(service)
            .UpdateScheduledActivityAsync(Guid.NewGuid(), Guid.NewGuid(), request);

        Assert.IsType(expectedResultType, result);
    }

    private static ScheduledActivity CreateScheduledActivity()
    {
        var activity = new TripActivity(
            "Museum",
            Category.Activities,
            new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1));

        return new ScheduledActivity(activity, new DateTime(2026, 12, 1, 10, 0, 0));
    }
}
