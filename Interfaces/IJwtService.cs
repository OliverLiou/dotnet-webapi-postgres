using System.Security.Claims;
using DotnetWebapiPostgres.Models.Entities;

namespace DotnetWebapiPostgres.Interfaces
{
    public interface IJwtService
    {
        string GenerateToken(User user, int? expiryHours = null, string tokenType = "access");
        ClaimsPrincipal GetPrincipalFromToken(string token, bool validateLifetime = true);
    }
}


