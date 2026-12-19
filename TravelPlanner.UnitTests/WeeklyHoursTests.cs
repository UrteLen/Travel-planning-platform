using TravelPlanner.Models;

namespace TravelPlanner.UnitTests;

public class WeeklyHoursTests
{
    private static readonly DateTime Monday = new(2026, 12, 14);

    [Theory]
    [InlineData(60, true)]
    [InlineData(61, false)]
    public void CanVisit_MustFinishByClosingTime(int minutes, bool expected)
    {
        var hours = new WeeklyHours([new(1, 540, 1020)]);

        Assert.Equal(expected, hours.CanVisit(Monday.AddHours(16), TimeSpan.FromMinutes(minutes)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void CanVisit_RequiresContinuousHoursAcrossMidnight(int nextOpening, bool expected)
    {
        var hours = new WeeklyHours([new(1, 1320, 1440), new(2, nextOpening, 120)]);

        Assert.Equal(expected, hours.CanVisit(Monday.AddHours(23), TimeSpan.FromHours(2)));
    }

    [Fact]
    public void Constructor_RejectsOverlappingPeriods()
    {
        Assert.Throws<ArgumentException>(() => new WeeklyHours([new(1, 540, 720), new(1, 700, 900)]));
    }

    [Fact]
    public void EmptySchedule_RejectsManualAndGeneratedVisits()
    {
        var hours = new WeeklyHours([]);
        var duration = TimeSpan.FromHours(1);

        Assert.False(hours.CanVisit(Monday, duration));
        Assert.False(hours.TrySchedule(Monday, duration, out _, out _));
    }

    [Fact]
    public void Equals_IgnoresInputOrder()
    {
        var first = new WeeklyHours([new(1, 540, 720), new(2, 600, 900)]);
        var second = new WeeklyHours([new(2, 600, 900), new(1, 540, 720)]);

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Equals_DetectsDifferentClosingTimes()
    {
        var first = new WeeklyHours([new(1, 540, 720)]);
        var second = new WeeklyHours([new(1, 540, 721)]);

        Assert.NotEqual(first, second);
    }
}
