using System.Security.Claims;
using DotnetWebapiStarter.Models.Entities;

namespace DotnetWebapiStarter.Interfaces
{
    public interface IJwtService
    {
        string GenerateToken(User user, int? expiryHours = null, string tokenType = "access");
        ClaimsPrincipal GetPrincipalFromToken(string token, bool validateLifetime = true);
    }
}


