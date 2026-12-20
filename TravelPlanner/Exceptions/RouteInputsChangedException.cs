namespace TravelPlanner.Exceptions;

public sealed class RouteInputsChangedException : Exception
{
    public RouteInputsChangedException()
        : base("The trip changed while generating the route. Please try again.")
    {
    }
}
