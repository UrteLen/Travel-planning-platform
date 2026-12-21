using NSubstitute;
using TravelPlanner.Enums;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ActivitySchedulingBranchTests
{
    private static readonly GeoLocation Location = new(54.6872, 25.2797);
    private readonly ActivitySchedulingService _service = new(Substitute.For<ITravelTimeEstimator>());

    private static ScheduledActivity Scheduled(int startHour, int startMinute = 0, TimeSpan? opens = null, TimeSpan? closes = null) =>
        new(new TripActivity("Place", Category.Activities, Location, TimeSpan.FromHours(1),
                openingTime: opens, closingTime: closes),
            new DateTime(2026, 12, 1, startHour, startMinute, 0));

    // Ends 11:00, the next one starts 12:00, so there is 1 hour of free time between them.
    [Theory]
    [InlineData(30, false)]
    [InlineData(90, true)]
    public void HasTravelTimeConflict_GivesTheSameAnswerInEitherOrder(int travelMinutes, bool expected)
    {
        var morning = Scheduled(10);
        var noon = Scheduled(12);
        var travel = TimeSpan.FromMinutes(travelMinutes);

        Assert.Equal(expected, _service.HasTravelTimeConflict(morning, noon, travel));
        Assert.Equal(expected, _service.HasTravelTimeConflict(noon, morning, travel));
    }

    [Theory]
    [InlineData(8, 0, true)]    // starts before opening
    [InlineData(10, 0, false)]  // fully inside 9:00-17:00
    [InlineData(16, 30, true)]  // ends 17:30, after closing
    public void HasOpeningHoursConflict_ChecksBothEndsOfTheVisit(int hour, int minute, bool expected)
    {
        var scheduled = Scheduled(hour, minute, TimeSpan.FromHours(9), TimeSpan.FromHours(17));

        Assert.Equal(expected, _service.HasOpeningHoursConflict(scheduled));
    }
}