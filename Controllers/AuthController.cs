using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using DotnetWebapiPostgres.DTOs.Requests.Auth;
using DotnetWebapiPostgres.DTOs.Responses;
using DotnetWebapiPostgres.DTOs.Responses.Auth;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Settings;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Swashbuckle.AspNetCore.Annotations;

namespace DotnetWebapiPostgres.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController(
        IJwtService jwtService,
        IAuthService authService,
        IUserService userService,
        ILogger<AuthController> logger,
        IOptions<JwtSettings> jwtOptions) : ControllerBase
    {
        private readonly IJwtService _jwtService = jwtService;
        private readonly IAuthService _authService = authService;
        private readonly IUserService _userService = userService;
        private readonly ILogger<AuthController> _logger = logger;
        private readonly JwtSettings _jwtSettings = jwtOptions.Value;

        [HttpPost("AdLogin")]
        [SwaggerOperation(Summary = "AD 登入", Description = "驗證 AD 帳號密碼；成功後建立或更新使用者資料，並回傳 JWT access token 與 refresh token")]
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
            var systemAutoUser = await _userService.GetSystemAutoUserAsync();
            var user = await _userService.CreateOrUpdateUserOnLoginAsync(
                userName,
                adUserInfo,
                systemAutoUser.Id);

            // 生成 JWT token
            var expiryInHours = _jwtSettings.ExpiryInHours;
            var refreshTokenExpiryInHours = _jwtSettings.RefreshTokenExpiryInHours;
            var accessToken = _jwtService.GenerateToken(user, expiryInHours, JwtTokenTypes.Access);
            var refreshToken = _jwtService.GenerateToken(user, refreshTokenExpiryInHours, JwtTokenTypes.Refresh);

            return Ok(new AuthResponse { AccessToken = accessToken, RefreshToken = refreshToken });
        }

        [HttpPost("Login")]
        [SwaggerOperation(Summary = "一般登入", Description = "驗證本機帳號密碼，成功後回傳 JWT access token 與 refresh token")]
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
            var systemAutoUser = await _userService.GetSystemAutoUserAsync();
            await _userService.UpdateLastLoginTimeAsync(user, systemAutoUser.Id);

            // 生成 JWT token
            var accessToken = _jwtService.GenerateToken(user, _jwtSettings.ExpiryInHours, JwtTokenTypes.Access);
            var refreshToken = _jwtService.GenerateToken(user, _jwtSettings.RefreshTokenExpiryInHours, JwtTokenTypes.Refresh);

            return Ok(new AuthResponse { AccessToken = accessToken, RefreshToken = refreshToken });
        }

        [HttpPost("RefreshToken")]
        [SwaggerOperation(Summary = "更新 Access Token", Description = "使用 refresh token 換發新的 access token，並沿用原 refresh token")]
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
