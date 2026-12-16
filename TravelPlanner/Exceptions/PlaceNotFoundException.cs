namespace TravelPlanner.Exceptions;

public class PlaceNotFoundException : Exception
{
    public string PlaceId { get; }

    public PlaceNotFoundException(string placeId)
        : base("Place was not found.")
    {
        PlaceId = placeId;
    }
}