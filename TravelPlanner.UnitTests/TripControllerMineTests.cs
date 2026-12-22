using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Controllers;

namespace TravelPlanner.UnitTests;

public class TripControllerMineTests
{
    [Fact]
    public async Task MineAsync_WithoutAUserIdClaim_ReturnsUnauthorized()
    {
        var controller = new TripController(null!)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = await controller.MineAsync();

        Assert.IsType<UnauthorizedResult>(result);
    }
}