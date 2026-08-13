using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Claims;
using System.Threading.Tasks;
using AutoMapper;
using DotnetWebapiPostgres.DTOs.Requests.User;
using DotnetWebapiPostgres.DTOs.Responses;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Swashbuckle.AspNetCore.Annotations;

namespace DotnetWebapiPostgres.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class UserController(
        IMapper mapper,
        IUserService userService,
        IRepositoryService<User, UserChangeLog, UserChangeLogDetail> userRepositoryService,
        RoleManager<Role> roleManager,
        IAuthService authService,
        ILogger<UserController> logger) : ControllerBase
    {
        private readonly IRepositoryService<User, UserChangeLog, UserChangeLogDetail>
            _userRepositoryService = userRepositoryService;
        private readonly IMapper _mapper = mapper;
        private readonly IUserService _userService = userService;
        private readonly RoleManager<Role> _roleManager = roleManager;
        private readonly IAuthService _authService = authService;
        private readonly ILogger<UserController> _logger = logger;

        [HttpGet("FindUsers/{currentPage}/{pageSize}")]
        [SwaggerOperation(Summary = "分頁查詢使用者", Description = "依頁碼、每頁筆數與選填關鍵字分頁查詢使用者及其角色資料")]
        public async Task<ActionResult<PagedResult<UserListItemDto>>> FindUsers(int currentPage, int pageSize, string? querySearch)
        {
            var sortColumns = new List<(string PropertyName, bool IsAscending)> { ("CreatedAt", false) };
            var (items, totalCount) = await _userRepositoryService.FindDataAsync(
                currentPage,
                pageSize,
                querySearch,
                null,
                sortColumns,
                user => user.Roles);

            var userList = _mapper.Map<List<UserListItemDto>>(items);
            var pagedResult = new PagedResult<UserListItemDto>(userList, totalCount);
            return Ok(pagedResult);
        }

        [HttpPut("UpdateMyProfile")]
        [SwaggerOperation(Summary = "更新個人資料", Description = "更新目前登入使用者的個人資料")]
        public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateMyProfileRequest request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrWhiteSpace(userId))
            {
                _logger.LogWarning("UpdateMyProfile 無法從 token 取得使用者識別");
                return Unauthorized(new ErrorResponse { Message = "認證失敗" });
            }

            try
            {
                var editorName = GetCurrentUserNameFromToken();
                await _userService.UpdateMyProfileAsync(userId, request, editorName);
                return Ok();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ErrorResponse { Message = ex.Message });
            }
        }

        [HttpPost("CreateUserByAdmin")]
        [SwaggerOperation(Summary = "建立本機使用者", Description = "由管理員建立本機使用者並指派角色")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateUserByAdmin([FromBody] CreateUserByAdminRequest request)
        {
            try
            {
                var editorName = GetCurrentUserNameFromToken();
                var userId = await _userService.CreateUserByAdminAsync(request, editorName);
                return StatusCode(StatusCodes.Status201Created, new { UserId = userId });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new ErrorResponse { Message = ex.Message });
            }
        }

        [HttpPut("UpdateUserByAdmin/{userId}")]
        [SwaggerOperation(Summary = "更新指定使用者", Description = "由管理員更新指定使用者的基本資料與角色權限")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateUserByAdmin(string userId, [FromBody] AdminUpdateUserRequest request)
        {
            try
            {
                var editorName = GetCurrentUserNameFromToken();
                await _userService.UpdateUserByAdminAsync(userId, request, editorName);
                return Ok();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ErrorResponse { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new ErrorResponse { Message = ex.Message });
            }
        }

        [HttpPost("UploadAvatar/{userId}")]
        [SwaggerOperation(Summary = "上傳使用者大頭貼", Description = "以 multipart/form-data 上傳使用者大頭貼，轉換為 WebP 格式儲存並回傳新的相對路徑")]
        public async Task<IActionResult> UploadAvatar(string userId, IFormFile file)
        {
            try
            {
                var editorName = GetCurrentUserNameFromToken();
                var avatarUrl = await _userService.UploadAvatarAsync(userId, file, editorName);
                return Ok(new { AvatarUrl = avatarUrl });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ErrorResponse { Message = ex.Message });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new ErrorResponse { Message = ex.Message });
            }
        }

        [HttpGet("GetRoles")]
        [SwaggerOperation(Summary = "取得所有角色", Description = "取得系統內全部角色及其說明")]
        public async Task<ActionResult<List<RoleResponse>>> GetRoles()
        {
            var roles = await _roleManager.Roles
                .Select(r => new RoleResponse
                {
                    RoleName = r.Name,
                    RoleDesc = r.RoleDesc
                })
                .ToListAsync();

            return Ok(roles);
        }

        [HttpGet("UserProfile")]
        [SwaggerOperation(Summary = "取得個人資料", Description = "取得目前登入使用者的姓名、Email 與角色等個人資料")]
        public async Task<ActionResult<UserInfoDto>> UserProfile()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrWhiteSpace(userId))
            {
                _logger.LogWarning("UserProfile 無法從 token 取得使用者識別");
                return Unauthorized(new ErrorResponse { Message = "認證失敗" });
            }

            var user = await _authService.GetUserWithRolesByIdAsync(userId);

            if (user == null)
            {
                _logger.LogWarning("UserProfile 查無使用者: {UserId}", userId);
                return NotFound(new ErrorResponse { Message = "查無使用者" });
            }

            var userInfo = _mapper.Map<UserInfoDto>(user);

            return Ok(userInfo);
        }

        /// <summary>
        /// 取得當前 JWT Token 的使用者名稱，供 RepositoryService 的 ChangeLog 紀錄使用
        /// </summary>
        private string GetCurrentUserNameFromToken()
        {
            var nameClaim = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)
                ?? throw new InvalidOperationException("JWT Token does not contain Name Claim");

            return nameClaim.Value;
        }
    }
}
