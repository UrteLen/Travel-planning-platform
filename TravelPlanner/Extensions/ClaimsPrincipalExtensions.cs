using System.Security.Claims;

namespace TravelPlanner.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId)
    {
        return Guid.TryParse(user.FindFirst("sub")?.Value, out userId);
    }
}
