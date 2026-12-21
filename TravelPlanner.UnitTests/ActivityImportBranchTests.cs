using TravelPlanner.Imports;
using TravelPlanner.Service;

namespace TravelPlanner.UnitTests;

public class ActivityImportBranchTests
{
    private readonly ActivityImportService _service = new();

    private static ActivityImportData Valid() => new()
    {
        Name = "Museum",
        Category = "Food",
        Latitude = 54.68,
        Longitude = 25.27,
        DurationHours = 1
    };

    [Fact]
    public void ConvertToActivities_WhenAnItemIsNull_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            _service.ConvertToActivities(new ActivityImportData[] { null! }));

        Assert.Equal("Activity cannot be null.", ex.Message);
    }

    [Theory]
    [InlineData(null, 25.27)]
    [InlineData(54.68, null)]
    public void ConvertToActivities_WhenACoordinateIsMissing_Throws(double? latitude, double? longitude)
    {
        var item = Valid();
        item.Latitude = latitude;
        item.Longitude = longitude;

        var ex = Assert.Throws<ArgumentException>(() => _service.ConvertToActivities(new[] { item }));

        Assert.Equal("Latitude and longitude are required.", ex.Message);
    }
}