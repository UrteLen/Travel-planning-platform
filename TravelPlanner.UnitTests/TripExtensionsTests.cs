using TravelPlanner.Enums;
using TravelPlanner.Extensions;
using TravelPlanner.Models;

namespace TravelPlanner.UnitTests;

public class TripExtensionsTests
{
    private static readonly GeoLocation London = new(51.5074, -0.1278);

    [Theory]
    [InlineData(ScheduleTravelMode.Walk)]
    [InlineData(ScheduleTravelMode.Drive)]
    public void GetTravelTimeZone_ForNonTransit_ReturnsNull(ScheduleTravelMode mode)
    {
        Assert.Null(new Trip().GetTravelTimeZone(mode, London));
    }

    [Fact]
    public void GetTravelTimeZone_ForTransit_PrefersTripDestination()
    {
        var trip = new Trip { DestinationLatitude = 54.6872, DestinationLongitude = 25.2797 };

        var zone = trip.GetTravelTimeZone(ScheduleTravelMode.Transit, London);

        Assert.Equal("Europe/Vilnius", zone?.Id);
    }

    [Fact]
    public void GetTravelTimeZone_ForTransitWithoutDestination_UsesOrigin()
    {
        var zone = new Trip().GetTravelTimeZone(ScheduleTravelMode.Transit, London);

        Assert.Equal("Europe/London", zone?.Id);
    }
}
