using Microsoft.AspNetCore.Diagnostics;

namespace TravelPlanner.Exceptions;

public class PlacesExceptionHandler : IExceptionHandler
{
    private readonly ILogger<PlacesExceptionHandler> _logger;

    public PlacesExceptionHandler(ILogger<PlacesExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (status, message) = exception switch
        {
            PlacesNotConfiguredException => (StatusCodes.Status503ServiceUnavailable, "Recommendations are not configured on the server"),
            PlacesProviderException => (StatusCodes.Status503ServiceUnavailable, "Recommendations are temporarily unavailable"),
            PlaceNotFoundException => (StatusCodes.Status404NotFound, "Place not found"),
            _ => (0, string.Empty)
        };

        if (status == 0)
        {
            return false;
        }

        _logger.LogWarning(exception, "Places request failed: {ExceptionType}", exception.GetType().Name);

        httpContext.Response.StatusCode = status;
        await httpContext.Response.WriteAsJsonAsync(new { error = message }, cancellationToken);

        return true;
    }
}