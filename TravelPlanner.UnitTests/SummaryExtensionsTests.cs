using TravelPlanner.Enums;
using TravelPlanner.Extensions;

namespace TravelPlanner.UnitTests;

public class SummaryExtensionsTests
{
    [Theory]
    [InlineData(ScheduleTravelMode.Walk, "Walking")]
    [InlineData(ScheduleTravelMode.Drive, "Driving")]
    [InlineData(ScheduleTravelMode.Transit, "Public transport")]
    public void ToLabel_UsesTheNamesShownInTheApp(ScheduleTravelMode mode, string expected)
    {
        Assert.Equal(expected, mode.ToLabel());
    }
}