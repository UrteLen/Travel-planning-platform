namespace TravelPlanner.Exceptions;

public class PlacesProviderException : Exception
{
    public PlacesProviderException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}