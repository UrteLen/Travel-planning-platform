using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using TravelPlanner.Exceptions;

namespace TravelPlanner.UnitTests;

public class PlacesExceptionHandlerTests
{
    private readonly PlacesExceptionHandler _handler = new(NullLogger<PlacesExceptionHandler>.Instance);

    [Fact]
    public async Task TryHandleAsync_PlacesNotConfigured_Returns503()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new PlacesNotConfiguredException(), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Contains("not configured", await ReadBodyAsync(context));
    }

    [Fact]
    public async Task TryHandleAsync_PlacesProviderFailure_Returns503()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new PlacesProviderException("Google is down."), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
        Assert.Contains("temporarily unavailable", await ReadBodyAsync(context));
    }

    [Fact]
    public async Task TryHandleAsync_PlaceNotFound_Returns404()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new PlaceNotFoundException("missing"), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.Contains("Place not found", await ReadBodyAsync(context));
    }

    [Fact]
    public async Task TryHandleAsync_UnknownException_ReturnsFalseAndLeavesResponseAlone()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new InvalidOperationException("other"), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static async Task<string> ReadBodyAsync(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        return await reader.ReadToEndAsync();
    }
}