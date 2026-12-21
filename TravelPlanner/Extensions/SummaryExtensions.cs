using TravelPlanner.Enums;

namespace TravelPlanner.Extensions;

public static class SummaryExtensions
{
    public static string ToLabel(this ScheduleTravelMode mode)
    {
        return mode switch
        {
            ScheduleTravelMode.Walk => "Walking",
            ScheduleTravelMode.Drive => "Driving",
            _ => "Public transport"
        };
    }
}