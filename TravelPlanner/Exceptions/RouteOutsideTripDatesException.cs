namespace TravelPlanner.Exceptions;

public sealed class RouteOutsideTripDatesException : Exception
{
    public RouteOutsideTripDatesException(string message) : base(message)
    {
    }
}
