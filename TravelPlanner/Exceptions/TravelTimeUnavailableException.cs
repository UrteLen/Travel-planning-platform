namespace TravelPlanner.Exceptions;

public sealed class TravelTimeUnavailableException : Exception
{
    public TravelTimeUnavailableException(Exception? innerException = null)
        : base("Travel time is currently unavailable. Please try again or check the activity locations.",
            innerException)
    {
    }
}
