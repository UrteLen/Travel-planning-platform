using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Controllers;
using TravelPlanner.Requests;

namespace TravelPlanner.UnitTests;

public class ActivityControllerAuthTests
{
    private static ActivityController WithoutUserId() => new(null!)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) }
        }
    };

    [Fact]
    public async Task UpdateAsync_WithoutAUserIdClaim_ReturnsUnauthorized()
    {
        var request = new AddActivityRequest("Museum", "Activities", 54, 25, 1);

        var result = await WithoutUserId().UpdateAsync(Guid.NewGuid(), Guid.NewGuid(), request);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task DeleteAsync_WithoutAUserIdClaim_ReturnsUnauthorized()
    {
        var result = await WithoutUserId().DeleteAsync(Guid.NewGuid(), Guid.NewGuid());

        Assert.IsType<UnauthorizedResult>(result);
    }
}