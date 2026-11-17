namespace TravelPlanner.Exceptions;

public class PlacesNotConfiguredException : Exception
{
    public PlacesNotConfiguredException()
        : base("The Google Places API key is not configured.")
    {
    }
}