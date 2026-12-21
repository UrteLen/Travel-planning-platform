using TravelPlanner.Models;

namespace TravelPlanner.UnitTests;

public class WeeklyHoursBranchTests
{
    private static readonly DateTime Monday = new(2026, 12, 21);

    // Monday 09:00-17:00
    private static WeeklyHours MondayOffice() => new(new[] { new OpeningPeriod(1, 540, 1020) });

    [Theory]
    [InlineData(-1, 0, 60)]
    [InlineData(7, 0, 60)]
    [InlineData(1, -1, 60)]
    [InlineData(1, 0, 1441)]
    [InlineData(1, 60, 60)]
    [InlineData(1, 90, 60)]
    public void Constructor_RejectsInvalidPeriods(int day, int start, int end)
    {
        Assert.Throws<ArgumentException>(() => new WeeklyHours(new[] { new OpeningPeriod(day, start, end) }));
    }

    [Fact]
    public void Constructor_AllowsTouchingPeriodsAndPeriodsOnDifferentDays()
    {
        var hours = new WeeklyHours(new[]
        {
            new OpeningPeriod(1, 0, 60),
            new OpeningPeriod(1, 60, 120),
            new OpeningPeriod(2, 0, 60)
        });

        Assert.Equal(3, hours.Periods.Count);
    }

    [Fact]
    public void CanVisit_WhenOpenAroundTheClock_AcceptsAVisitLongerThanAWeek()
    {
        var always = new WeeklyHours(Enumerable.Range(0, 7).Select(day => new OpeningPeriod(day, 0, 1440)).ToArray());

        Assert.True(always.CanVisit(Monday, TimeSpan.FromDays(10)));
    }

    [Fact]
    public void TrySchedule_WhenArrivingBeforeOpening_StartsWhenItOpens()
    {
        var scheduled = MondayOffice().TrySchedule(Monday.AddHours(7), TimeSpan.FromHours(1), out var start, out var end);

        Assert.True(scheduled);
        Assert.Equal(Monday.AddHours(9), start);
        Assert.Equal(Monday.AddHours(10), end);
    }

    [Fact]
    public void TrySchedule_WhenArrivingWhileOpen_StartsAtArrival()
    {
        var scheduled = MondayOffice().TrySchedule(Monday.AddHours(10.5), TimeSpan.FromHours(1), out var start, out var end);

        Assert.True(scheduled);
        Assert.Equal(Monday.AddHours(10.5), start);
        Assert.Equal(Monday.AddHours(11.5), end);
    }

    [Fact]
    public void TrySchedule_OnADayWithoutOpeningHours_ReturnsFalse()
    {
        var scheduled = MondayOffice().TrySchedule(Monday.AddDays(1).AddHours(10), TimeSpan.FromHours(1), out var start, out var end);

        Assert.False(scheduled);
        Assert.Equal(default, start);
        Assert.Equal(default, end);
    }

    [Fact]
    public void TrySchedule_WhenTheVisitDoesNotFitBeforeClosing_ReturnsFalse()
    {
        Assert.False(MondayOffice().TrySchedule(Monday.AddHours(16.5), TimeSpan.FromHours(1), out _, out _));
    }

    [Fact]
    public void TrySchedule_WhenTheFirstPeriodIsTooShort_UsesTheNextOne()
    {
        var hours = new WeeklyHours(new[] { new OpeningPeriod(1, 0, 60), new OpeningPeriod(1, 120, 240) });

        var scheduled = hours.TrySchedule(Monday, TimeSpan.FromMinutes(90), out var start, out var end);

        Assert.True(scheduled);
        Assert.Equal(Monday.AddHours(2), start);
        Assert.Equal(Monday.AddHours(3.5), end);
    }

    [Fact]
    public void Equals_HandlesNullOtherTypesAndEqualInstances()
    {
        var hours = MondayOffice();
        var same = MondayOffice();

        Assert.False(hours.Equals(null));
        Assert.False(hours.Equals((object)"Monday"));
        Assert.True(hours.Equals((object)same));
        Assert.Equal(hours.GetHashCode(), same.GetHashCode());
    }
}