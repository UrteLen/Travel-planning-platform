using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using TravelPlanner.Exceptions;

namespace TravelPlanner.UnitTests;

public class ChecklistExceptionHandlerTests
{
    private readonly ChecklistExceptionHandler _handler = new(NullLogger<ChecklistExceptionHandler>.Instance);

    [Fact]
    public async Task TryHandleAsync_NotTripParticipant_Returns403()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new NotTripParticipantException(Guid.NewGuid()), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
        Assert.Contains("not a participant", await ReadBodyAsync(context));
    }

    [Fact]
    public async Task TryHandleAsync_ChecklistItemNotFound_Returns404()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new ChecklistItemNotFoundException(Guid.NewGuid()), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status404NotFound, context.Response.StatusCode);
        Assert.Contains("not found", await ReadBodyAsync(context));
    }

    [Fact]
    public async Task TryHandleAsync_DuplicateChecklistItem_Returns409()
    {
        var context = CreateContext();

        var handled = await _handler.TryHandleAsync(context, new DuplicateChecklistItemException("Passport"), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.Contains("already exists", await ReadBodyAsync(context));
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