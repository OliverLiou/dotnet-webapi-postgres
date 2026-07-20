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
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Annotations;

namespace DotnetWebapiPostgres.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class UserController(
        IMapper mapper,
        IUserService userService,
        IRepositoryService<User, UserLog> userRepositoryService) : ControllerBase
    {
        private readonly IRepositoryService<User, UserLog> _userRepositoryService = userRepositoryService;
        private readonly IMapper _mapper = mapper;
        private readonly IUserService _userService = userService;

        [HttpGet("FindUsers/{currentPage}/{pageSize}")]
        [SwaggerOperation(Description = "分頁查詢使用者資料")]
        public async Task<ActionResult<PagedResult<UserResponse>>> FindUsers(int currentPage, int pageSize, string? querySearch)
        {
            var sortColumns = new List<(string PropertyName, bool IsAscending)> { ("CreatedAt", false) };
            Expression<Func<User, bool>>? predicate = u => u.IsActive; // 只查詢 isActive 為 true 的使用者
            var (items, totalCount) = await _userRepositoryService.FindDataAsync(currentPage, pageSize, querySearch, predicate, sortColumns);

            var userList = _mapper.Map<List<UserResponse>>(items);
            var pagedResult = new PagedResult<UserResponse>(userList, totalCount);
            return Ok(pagedResult);
        }

        [HttpPut("UpdateUser/{userId}")]
        [SwaggerOperation(Description = "更新使用者基本資料")]
        public async Task<IActionResult> UpdateUser(string userId, [FromBody] UpdateUserRequest request)
        {
            try
            {
                var editorName = GetCurrentUserNameFromToken();
                await _userService.UpdateUserAsync(userId, request, editorName);
                return Ok();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ErrorResponse { Message = ex.Message });
            }
        }

        [HttpPut("UpdateUserRoles/{userId}")]
        [SwaggerOperation(Description = "更新使用者角色權限 (僅限 Admin)")]
        [Authorize(Roles = "Admin")] // 限制只有 Admin 角色可以調用此 API
        public async Task<IActionResult> UpdateUserRoles(string userId, [FromBody] UpdateUserRolesRequest request)
        {
            try
            {
                var editorName = GetCurrentUserNameFromToken();
                await _userService.UpdateUserRolesAsync(userId, request.Roles, editorName);
                return Ok();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new ErrorResponse { Message = ex.Message });
            }
            catch (Exception)
            {
                return BadRequest(new ErrorResponse { Message = "更新角色權限時發生錯誤" });
            }
        }

        /// <summary>
        /// 上傳使用者大頭貼 (multipart/form-data)，後端轉檔為 WebP 並儲存
        /// </summary>
        [HttpPost("UploadAvatar/{userId}")]
        [SwaggerOperation(Description = "上傳使用者大頭貼，轉檔為 WebP 格式儲存，回傳新的相對路徑")]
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

        /// <summary>
        /// 取得當前JWT Token的使用者名稱，供 RepositoryService 的 Log 紀錄使用
        /// </summary>
        private string GetCurrentUserNameFromToken()
        {
            var nameClaim = User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Name)
                ?? throw new InvalidOperationException("JWT Token does not contain Name Claim");

            return nameClaim.Value;
        }
    }
}
