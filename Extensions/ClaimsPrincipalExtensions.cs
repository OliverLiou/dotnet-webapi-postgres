using System.Security.Claims;

namespace DotnetWebapiStarter.Extensions;

public static class ClaimsPrincipalExtensions
{
    public static string GetRequiredUserId(this ClaimsPrincipal principal)
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new InvalidOperationException("JWT Token does not contain a valid NameIdentifier Claim");
        }

        return userId;
    }
}
