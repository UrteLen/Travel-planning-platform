using GeoTimeZone;
using TravelPlanner.Enums;
using TravelPlanner.Models;

namespace TravelPlanner.Extensions;

public static class TripExtensions
{
    public static TimeZoneInfo? GetTravelTimeZone(this Trip trip, ScheduleTravelMode mode, GeoLocation origin)
    {
        if (mode != ScheduleTravelMode.Transit)
        {
            return null;
        }

        var latitude = trip.DestinationLatitude ?? origin.Latitude;
        var longitude = trip.DestinationLongitude ?? origin.Longitude;
        var zoneId = TimeZoneLookup.GetTimeZone(latitude, longitude).Result;
        return TimeZoneInfo.FindSystemTimeZoneById(zoneId);
    }
}
