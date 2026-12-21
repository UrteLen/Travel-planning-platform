using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Controllers;
using TravelPlanner.Enums;
using TravelPlanner.Requests;

namespace TravelPlanner.UnitTests;

public class PlanControllerTests
{
    [Fact]
    public async Task GenerateAsync_WithoutAUserIdClaim_ReturnsUnauthorized()
    {
        var controller = new PlanController(null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
            }
        };
        var request = new GeneratePlanRequest(0, 0, new DateTime(2026, 12, 1, 9, 0, 0), ScheduleTravelMode.Walk, "Urte");

        var result = await controller.GenerateAsync(Guid.NewGuid(), request, TestContext.Current.CancellationToken);

        Assert.IsType<UnauthorizedResult>(result);
    }
}