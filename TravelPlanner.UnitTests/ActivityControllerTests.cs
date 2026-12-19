using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using TravelPlanner.Controllers;
using TravelPlanner.Data;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Requests;
using TravelPlanner.Responses;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ActivityControllerTests
{
    [Theory]
    [InlineData("Unknown", 1, "Invalid category.")]
    [InlineData("Activities", 0, "Activity duration must be a finite number greater than zero.")]
    public async Task AddAsync_WhenInputIsInvalid_ReturnsBadRequest(
        string category,
        double durationHours,
        string expectedMessage)
    {
        await using var db = CreateUnconfiguredDbContext();
        var controller = CreateController(db);
        var request = new AddActivityRequest(
            Name: "Museum",
            Category: category,
            Latitude: 54.6872,
            Longitude: 25.2797,
            DurationHours: durationHours);

        var result = await controller.AddAsync(Guid.NewGuid(), request);

        Assert.Equal(expectedMessage, Assert.IsType<BadRequestObjectResult>(result).Value);
    }

    [Fact]
    public async Task ImportAsync_WhenFileIsEmpty_ReturnsBadRequestWithoutOpeningFile()
    {
        await using var db = CreateUnconfiguredDbContext();
        var controller = CreateController(db);
        var file = new EmptyUpload();

        var result = await controller.ImportAsync(Guid.NewGuid(), file);

        Assert.Equal("File is empty.", Assert.IsType<BadRequestObjectResult>(result).Value);
        Assert.False(file.WasOpened);
    }

    [Fact]
    public async Task ImportAsync_WhenJsonIsMalformed_ReturnsBadRequest()
    {
        await using var db = CreateUnconfiguredDbContext();
        var controller = CreateController(db);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("[invalid"));
        var file = new FormFile(stream, 0, stream.Length, "file", "activities.json");

        var result = await controller.ImportAsync(Guid.NewGuid(), file);

        Assert.Equal("Invalid JSON file.", Assert.IsType<BadRequestObjectResult>(result).Value);
    }

    [Fact]
    public async Task AddAsync_WhenCreated_ReturnsMappedActivity()
    {
        var activity = CreateActivity();
        var request = new AddActivityRequest("Museum", "Activities", 54.6872, 25.2797, 1);
        var service = Substitute.For<ITripActivityService>();
        service.AddActivityAsync(
                Arg.Any<Guid>(),
                request.Name,
                request.Category,
                request.Latitude,
                request.Longitude,
                request.DurationHours,
                request.EstimatedCost,
                request.Optional,
                request.OpeningTime,
                request.ClosingTime,
                request.WeeklyHours)
            .Returns(activity);
        var controller = new ActivityController(service);

        var result = await controller.AddAsync(Guid.NewGuid(), request);

        var response = Assert.IsType<ActivityResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(activity.Id, response.Id);
        Assert.Equal(activity.Name, response.Name);
        Assert.Equal(activity.EstimatedCost, response.EstimatedCost);
    }

    [Fact]
    public async Task ImportAsync_WhenServiceImportsActivity_ReturnsMappedList()
    {
        var activity = CreateActivity();
        var service = Substitute.For<ITripActivityService>();
        service.ImportActivitiesAsync(Arg.Any<Guid>(), Arg.Any<Stream>())
            .Returns(new List<TripActivity> { activity });
        var controller = new ActivityController(service);
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("[]"));
        var file = new FormFile(stream, 0, stream.Length, "file", "activities.json");

        var result = await controller.ImportAsync(Guid.NewGuid(), file);

        var activities = Assert.IsType<List<ActivityResponse>>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(activity.Id, Assert.Single(activities).Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetActivities_WhenTripExists_ReturnsMappedList(bool prioritized)
    {
        var activity = CreateActivity();
        var tripId = Guid.NewGuid();
        var selected = new List<TripActivity> { activity };
        var service = Substitute.For<ITripActivityService>();
        service.GetPrioritizedActivitiesAsync(tripId).Returns(selected);
        service.GetSelectedActivitiesAsync(tripId, 20m, 2)
            .Returns(((List<TripActivity>?)selected, (string?)null));
        var controller = new ActivityController(service);

        var result = prioritized
            ? await controller.GetPrioritizedActivitiesAsync(tripId)
            : await controller.GetSelectedActivitiesAsync(tripId, 20m, 2);

        var activities = Assert.IsType<List<ActivityResponse>>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(activity.Id, Assert.Single(activities).Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetActivities_WhenTripIsMissing_ReturnsNotFound(bool prioritized)
    {
        var tripId = Guid.NewGuid();
        var service = Substitute.For<ITripActivityService>();
        service.GetPrioritizedActivitiesAsync(tripId).Returns((List<TripActivity>?)null);
        service.GetSelectedActivitiesAsync(tripId, 20m, 2)
            .Returns(((List<TripActivity>?)null, (string?)null));
        var controller = new ActivityController(service);

        var result = prioritized
            ? await controller.GetPrioritizedActivitiesAsync(tripId)
            : await controller.GetSelectedActivitiesAsync(tripId, 20m, 2);

        Assert.Equal("Trip not found.", Assert.IsType<NotFoundObjectResult>(result).Value);
    }

    [Fact]
    public async Task GetSelectedActivitiesAsync_WhenBudgetIsRejected_ReturnsBadRequest()
    {
        const string message = "Budget must be non-negative.";
        var service = Substitute.For<ITripActivityService>();
        service.GetSelectedActivitiesAsync(Arg.Any<Guid>(), -1m, 2)
            .Returns(((List<TripActivity>?)null, (string?)message));
        var controller = new ActivityController(service);

        var result = await controller.GetSelectedActivitiesAsync(Guid.NewGuid(), -1m, 2);

        Assert.Equal(message, Assert.IsType<BadRequestObjectResult>(result).Value);
    }

    private static TripActivity CreateActivity()
    {
        return new TripActivity(
            "Museum", Category.Activities, new GeoLocation(54.6872, 25.2797),
            TimeSpan.FromHours(1), estimatedCost: 12m);
    }

    private static TravelPlannerDbContext CreateUnconfiguredDbContext()
    {
        return new TravelPlannerDbContext(
            new DbContextOptionsBuilder<TravelPlannerDbContext>().Options);
    }

    private static ActivityController CreateController(TravelPlannerDbContext db)
    {
        var service = new ActivityManagementService(
            db,
            new ActivityService(),
            new ActivityImportService(),
            new ActivityVotingService(),
            new ActivitySchedulingService(new StraightLineTravelTimeEstimator()));

        return new ActivityController(service);
    }

    private sealed class EmptyUpload : IFormFile
    {
        public long Length => 0;
        public bool WasOpened { get; private set; }
        public string ContentType => "application/json";
        public string ContentDisposition => string.Empty;
        public IHeaderDictionary Headers { get; } = new HeaderDictionary();
        public string Name => "file";
        public string FileName => "activities.json";

        public Stream OpenReadStream()
        {
            WasOpened = true;
            return new MemoryStream();
        }

        public void CopyTo(Stream target) => throw new NotSupportedException();

        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }
}
