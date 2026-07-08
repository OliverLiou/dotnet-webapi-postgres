using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Services
{
    /// <summary>
    /// 動態 Claim 轉換器：驗證成功後注入額外 Claim
    /// </summary>
    public class CustomClaimsTransformation : IClaimsTransformation
    {
        private readonly IUserService _userService;
        private const string MarkerClaimType = "DynamicClaimsLoaded";

        public CustomClaimsTransformation(IUserService userService)
        {
            _userService = userService;
        }

        public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            // 1. 等冪性檢查：避免同一次 Request 內重複載入
            if (principal.HasClaim(c => c.Type == MarkerClaimType))
            {
                return principal;
            }

            var clone = principal.Clone();
            var newIdentity = (ClaimsIdentity)clone.Identity!;

            // 2. 取得 JWT Token 中驗證通過的使用者名稱
            var userName = principal.FindFirst(ClaimTypes.Name)?.Value;
            if (string.IsNullOrEmpty(userName))
            {
                return principal;
            }

            try
            {
                // 3. 自 UserService 取得角色清單 (優先命中快取)
                var roles = await _userService.GetUserRolesByNameAsync(userName);

                // 4. 動態注入角色 Claims
                foreach (var role in roles)
                {
                    if (!newIdentity.HasClaim(ClaimTypes.Role, role))
                    {
                        newIdentity.AddClaim(new Claim(ClaimTypes.Role, role));
                    }
                }

                // 5. 標記已載入
                newIdentity.AddClaim(new Claim(MarkerClaimType, "true"));
            }
            catch (Exception)
            {
                // 記錄 Log，但不中斷 API 請求流程
            }

            return clone;
        }
    }
}
