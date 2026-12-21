using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using TravelPlanner.Controllers;

namespace TravelPlanner.UnitTests;

public class AuthControllerMeTests
{
    private static JsonElement CallMe(params Claim[] claims)
    {
        var controller = new AuthController(null!, null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")) }
            }
        };

        var ok = Assert.IsType<OkObjectResult>(controller.Me());
        return JsonSerializer.SerializeToElement(ok.Value);
    }

    [Fact]
    public void Me_ReturnsTheClaimsOfTheUser()
    {
        var body = CallMe(new Claim("sub", "u-1"), new Claim("email", "a@b.lt"), new Claim("name", "Urte"));

        Assert.Equal("u-1", body.GetProperty("userId").GetString());
        Assert.Equal("a@b.lt", body.GetProperty("email").GetString());
        Assert.Equal("Urte", body.GetProperty("name").GetString());
    }

    [Fact]
    public void Me_WhenClaimsAreMissing_ReturnsNulls()
    {
        var body = CallMe();

        Assert.Equal(JsonValueKind.Null, body.GetProperty("userId").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("email").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("name").ValueKind);
    }
}