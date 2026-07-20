using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using DotnetWebapiPostgres.DTOs.Requests.Auth;
using DotnetWebapiPostgres.DTOs.Responses;
using DotnetWebapiPostgres.DTOs.Responses.Auth;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace DotnetWebapiPostgres.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController(
        IJwtService jwtService,
        IAuthService authService,
        IUserService userService,
        IConfiguration configuration,
        ILogger<AuthController> logger,
        IOptions<JwtSettings> jwtOptions) : ControllerBase
    {
        private readonly IJwtService _jwtService = jwtService;
        private readonly IAuthService _authService = authService;
        private readonly IUserService _userService = userService;
        private readonly string _systemUserName = configuration["SystemName"] ?? "System";
        private readonly ILogger<AuthController> _logger = logger;
        private readonly JwtSettings _jwtSettings = jwtOptions.Value;
        
        /// <summary>
        /// AD 登入，驗證成功後會自動建立使用者資料（如果尚未存在），並回傳 JWT access token 和 refresh token
        /// </summary>
        [HttpPost("AdLogin")]
        public async Task<ActionResult<AuthResponse>> AdLogin([FromBody] AdLoginRequest request)
        {
            var userName = request.UserName;
            var password = request.Password;

            // 透過 AD 驗證帳號密碼，並同時取得使用者資料
            var (isValid, adUserInfo, errorMessage) = await _authService.AuthenticateAndFetchAdUserAsync(userName, password);

            if (!isValid || adUserInfo == null)
            {
                _logger.LogWarning("AD 登入驗證失敗: {UserName}, 原因: {Error}", userName, errorMessage);
                return BadRequest(new ErrorResponse { Message = errorMessage ?? "驗證失敗" });
            }

            // 透過 UserService 建立或更新使用者資料，並更新最後登入時間
            var user = await _userService.CreateOrUpdateUserOnLoginAsync(userName, adUserInfo, _systemUserName);
            

            // 生成 JWT token
            var expiryInHours = _jwtSettings.ExpiryInHours;
            var refreshTokenExpiryInHours = _jwtSettings.RefreshTokenExpiryInHours;
            var accessToken = _jwtService.GenerateToken(user, expiryInHours, JwtTokenTypes.Access);
            var refreshToken = _jwtService.GenerateToken(user, refreshTokenExpiryInHours, JwtTokenTypes.Refresh);

            return Ok(new AuthResponse { AccessToken = accessToken, RefreshToken = refreshToken });
        }

        /// <summary>
        /// 一般登入，驗證成功後會回傳 JWT access token 和 refresh token
        /// </summary>
        [HttpPost("Login")]
        public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
        {
            var userName = request.UserName;
            var password = request.Password;

            var (isValid, user) = await _authService.PasswordAuthenticateAsync(userName, password);

            if (!isValid || user == null)
            {
                _logger.LogWarning("一般登入驗證失敗: {UserName}", userName);
                return BadRequest(new ErrorResponse { Message = "帳號或密碼錯誤" });
            }

            if (!user.IsActive)
            {
                _logger.LogWarning("一般登入失敗：帳號已停用: {UserName}", userName);
                return BadRequest(new ErrorResponse { Message = "帳號已停用" });
            }

            // 更新最後登入時間
            await _userService.UpdateLastLoginTimeAsync(user, _systemUserName);

            // 生成 JWT token
            var accessToken = _jwtService.GenerateToken(user, _jwtSettings.ExpiryInHours, JwtTokenTypes.Access);
            var refreshToken = _jwtService.GenerateToken(user, _jwtSettings.RefreshTokenExpiryInHours, JwtTokenTypes.Refresh);

            return Ok(new AuthResponse { AccessToken = accessToken, RefreshToken = refreshToken });
        }

        /// <summary>
        /// 取得使用者個人資料，包含姓名、Email、角色等資訊
        /// </summary>
        [Authorize]
        [HttpGet("UserProfile")]
        public async Task<ActionResult<UserInfoDto>> UserProfile()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                _logger.LogWarning("UserProfile 無法從 token 取得使用者識別");
                return Unauthorized(new ErrorResponse { Message = "認證失敗" });
            }

            var user = await _authService.GetUserByIdAsync(userId);

            if (user == null)
            {
                _logger.LogWarning("UserProfile 查無使用者: {UserId}", userId);
                return NotFound(new ErrorResponse { Message = "查無使用者" });
            }

            var roleNames = await _authService.GetUserRoleNamesAsync(user);

            // DB 中 AvatarUrl 為相對路徑 (如 /avatars/xxx.webp)，需以當前請求的 Scheme+Host 動態組合為完整 URL
            string? fullAvatarUrl = null;
            if (!string.IsNullOrWhiteSpace(user.AvatarUrl))
            {
                var baseUrl = $"{Request.Scheme}://{Request.Host}";
                fullAvatarUrl = $"{baseUrl}{user.AvatarUrl}";
            }

            var userInfo = new UserInfoDto
            {
                Id = user.Id,
                UserName = user.UserName ?? string.Empty,
                EmployeeName = user.EmployeeName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                AvatarUrl = fullAvatarUrl,
                PhoneNumber = user.PhoneNumber,
                IsActive = user.IsActive,
                RoleNames = [.. roleNames]
            };

            return Ok(userInfo);
        }

        
        /// <summary>
        /// 使用 refresh token 換發新的 access token, 沿用原 refresh token(不另行換發)
        /// </summary>
        [HttpPost("RefreshToken")]
        public async Task<ActionResult<AuthResponse>> RefreshToken([FromBody] RefreshTokenRequest request)
        {
            ClaimsPrincipal refreshPrincipal;
            ClaimsPrincipal accessPrincipal;

            try
            {
                refreshPrincipal = _jwtService.GetPrincipalFromToken(request.RefreshToken);
                accessPrincipal = _jwtService.GetPrincipalFromToken(request.AccessToken, false);
            }
            catch (SecurityTokenException ex)
            {
                _logger.LogWarning(ex, "RefreshToken 驗證失敗");
                return Unauthorized(new ErrorResponse { Message = "Token 驗證失敗" });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "RefreshToken 缺少必要 token");
                return BadRequest(new ErrorResponse { Message = "AccessToken 與 RefreshToken 為必填欄位" });
            }

            var refreshUserId = refreshPrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var accessUserId = accessPrincipal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(refreshUserId) || string.IsNullOrWhiteSpace(accessUserId))
            {
                _logger.LogWarning("RefreshToken 無法解析使用者識別");
                return Unauthorized(new ErrorResponse { Message = "Token 內容無效" });
            }

            if (!string.Equals(refreshUserId, accessUserId, StringComparison.Ordinal))
            {
                _logger.LogWarning("RefreshToken 與 AccessToken 使用者不一致");
                return Unauthorized(new ErrorResponse { Message = "AccessToken 與 RefreshToken 不一致" });
            }

            var tokenType = refreshPrincipal.FindFirst("token_type")?.Value;
            if (tokenType != JwtTokenTypes.Refresh)
                return Unauthorized(new ErrorResponse { Message = "提供的 RefreshToken 型別不是 refresh" });

            var user = await _authService.GetUserByIdAsync(refreshUserId);

            if (user == null)
            {
                _logger.LogWarning("RefreshToken 查無使用者: {UserId}", refreshUserId);
                return NotFound(new ErrorResponse { Message = "查無使用者" });
            }

            var newAccessToken = _jwtService.GenerateToken(user, _jwtSettings.ExpiryInHours, JwtTokenTypes.Access);

            return Ok(new AuthResponse
            {
                AccessToken = newAccessToken,
                RefreshToken = request.RefreshToken
            });
        }

    }
}

