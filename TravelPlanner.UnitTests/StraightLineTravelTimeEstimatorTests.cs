using TravelPlanner.Enums;
using TravelPlanner.Exceptions;
using TravelPlanner.Models;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class StraightLineTravelTimeEstimatorTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;
    private static readonly GeoLocation Origin = new(0, 0);
    private static readonly GeoLocation Destination = new(0, 1);
    private static readonly DateTime Departure = new(2026, 12, 1, 9, 0, 0);
    private readonly StraightLineTravelTimeEstimator _estimator = new();

    [Fact]
    public async Task EstimateAsync_WhenOriginEqualsDestination_ReturnsZero()
    {
        var time = await _estimator.EstimateAsync(Origin, Origin, ScheduleTravelMode.Walk, Departure, null, Token);

        Assert.Equal(TimeSpan.Zero, time);
    }

    [Fact]
    public async Task EstimateAsync_DrivingIsEightTimesFasterThanWalking()
    {
        var walk = await _estimator.EstimateAsync(Origin, Destination, ScheduleTravelMode.Walk, Departure, null, Token);
        var drive = await _estimator.EstimateAsync(Origin, Destination, ScheduleTravelMode.Drive, Departure, null, Token);

        Assert.True(walk > TimeSpan.Zero);
        Assert.Equal(8, walk / drive, 3);
    }

    [Fact]
    public void EstimateAsync_ForTransit_ReportsThatTravelTimeIsUnavailable()
    {
        Assert.Throws<TravelTimeUnavailableException>(() =>
        {
            _ = _estimator.EstimateAsync(Origin, Destination, ScheduleTravelMode.Transit, Departure, null, Token);
        });
    }

    [Fact]
    public void EstimateAsync_ForAnUnknownMode_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
        {
            _ = _estimator.EstimateAsync(Origin, Destination, (ScheduleTravelMode)99, Departure, null, Token);
        });
    }
}