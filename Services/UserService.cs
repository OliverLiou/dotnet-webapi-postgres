using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Context;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.DTOs.Requests.User;

namespace DotnetWebapiPostgres.Services
{
    /// <summary>
    /// 使用者業務邏輯服務實作
    /// </summary>
    public class UserService(
        IAuthService authService,
        IRepositoryService<User, UserLog> userRepository,
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        IRepositoryService<IdentityUserRole<string>, UserRoleLog> userRoleRepository,
        TemplateContext context,
        IMemoryCache memoryCache) : IUserService
    {
        private readonly IAuthService _authService = authService;
        private readonly IRepositoryService<User, UserLog> _userRepository = userRepository;
        private readonly UserManager<User> _userManager = userManager;
        private readonly RoleManager<Role> _roleManager = roleManager;
        private readonly IRepositoryService<IdentityUserRole<string>, UserRoleLog> _userRoleRepository = userRoleRepository;
        private readonly TemplateContext _context = context;
        private readonly IMemoryCache _cache = memoryCache;

        /// <summary>
        /// AD 登入成功後，建立或更新使用者資料，並更新最後登入時間
        /// </summary>
        public async Task<User> CreateOrUpdateUserOnLoginAsync(string userName, AdUserInfoDto adUserInfo, string systemUserName)
        {
            // 1. 查詢 DB 是否已有該使用者
            var user = await _authService.GetUserByUserNameAsync(userName);

            // 2. 如果沒有，建立新使用者實體 (使用對應方法)
            user ??= MapAdUserInfoToUser(userName, adUserInfo);

            // 3. 更新最後登入時間
            user.LastLoginAt = DateTime.UtcNow;

            // 4. 呼叫 Repository 儲存實體
            await _userRepository.SaveSingleDataAsync(user, systemUserName);

            return user;
        }

        /// <summary>
        /// 將 AD 使用者資訊 DTO 對應並轉換為系統的 User 實體
        /// </summary>
        public User MapAdUserInfoToUser(string userName, AdUserInfoDto adUserInfo)
        {
            return new User
            {
                UserName = userName,
                EmployeeName = (adUserInfo.Surname ?? null) + (adUserInfo.GivenName ?? null),
                Email = adUserInfo.EmailAddress ?? null,
                NormalizedUserName = userName.ToUpper(),
                NormalizedEmail = adUserInfo.EmailAddress?.ToUpper() ?? null,
                CreatedAt = DateTime.UtcNow,
                IsActive = true
            };
        }

        /// <summary>
        /// 更新使用者基本資料
        /// </summary>
        public async Task UpdateUserAsync(string userId, UpdateUserRequest request, string editorName)
        {
            var user = await _userRepository.GetDataWithIdAsync([userId])
                ?? throw new KeyNotFoundException("查無此使用者");

            user.EmployeeName = request.EmployeeName;
            user.Email = request.Email;
            user.PhoneNumber = request.PhoneNumber;
            user.IsActive = request.IsActive;

            await _userRepository.SaveSingleDataAsync(user, editorName);
        }

        /// <summary>
        /// 更新使用者角色權限 (使用 RepositoryService 進行 Delete 與 Save Multiple 實作，並使用 Transaction 保證原子性)
        /// </summary>
        public async Task UpdateUserRolesAsync(string userId, List<string> roles, string editorName)
        {
            var user = await _userManager.FindByIdAsync(userId)
                ?? throw new KeyNotFoundException("查無此使用者");

            var currentRoles = await _userManager.GetRolesAsync(user);
            var rolesToAddNames = roles.Except(currentRoles).ToList();
            var rolesToRemoveNames = currentRoles.Except(roles).ToList();

            // 1. 使用 Union() 聯集所有待處理的角色名稱，並在單次資料庫請求中查出所有對應的角色實體
            var allRequiredRoleNames = rolesToAddNames.Union(rolesToRemoveNames).ToList();
            var rolesInDb = await _roleManager.Roles
                .Where(r => allRequiredRoleNames.Contains(r.Name!))
                .ToListAsync();

            var roleMap = rolesInDb.ToDictionary(r => r.Name!, r => r.Id);

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 2. 刪除角色：使用 DeleteSingleDataAsync
                foreach (var name in rolesToRemoveNames)
                {
                    if (roleMap.TryGetValue(name, out var roleId))
                    {
                        // 刪除關聯，主鍵為 [UserId, RoleId]
                        await _userRoleRepository.DeleteSingleDataAsync([userId, roleId], editorName);
                    }
                }

                // 3. 新增角色：使用 SaveMultipleDataAsync
                var userRolesToAdd = new List<IdentityUserRole<string>>();
                foreach (var name in rolesToAddNames)
                {
                    if (roleMap.TryGetValue(name, out var roleId))
                    {
                        userRolesToAdd.Add(new IdentityUserRole<string>
                        {
                            UserId = userId,
                            RoleId = roleId
                        });
                    }
                }

                if (userRolesToAdd.Count > 0)
                {
                    await _userRoleRepository.SaveMultipleDataAsync(userRolesToAdd, editorName);
                }

                await transaction.CommitAsync();

                // 成功寫入資料庫後，清除該使用者在 Memory Cache 中的角色快取
                if (!string.IsNullOrEmpty(user.UserName))
                {
                    string cacheKey = $"UserRoles_{user.UserName.ToUpper()}";
                    _cache.Remove(cacheKey);
                }
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        /// <summary>
        /// 更新使用者最後登入時間
        /// </summary>
        public async Task UpdateLastLoginTimeAsync(User user, string systemUserName)
        {
            user.LastLoginAt = DateTime.UtcNow;
            await _userRepository.SaveSingleDataAsync(user, systemUserName);
        }

        /// <summary>
        /// 根據使用者名稱取得其角色列表 (含 Memory Cache 快取機制)
        /// </summary>
        public async Task<IList<string>> GetUserRolesByNameAsync(string userName)
        {
            if (string.IsNullOrEmpty(userName))
            {
                return new List<string>();
            }

            string cacheKey = $"UserRoles_{userName.ToUpper()}";

            if (!_cache.TryGetValue(cacheKey, out IList<string>? roles) || roles == null)
            {
                var user = await _userManager.FindByNameAsync(userName);
                if (user == null)
                {
                    return new List<string>();
                }

                roles = await _userManager.GetRolesAsync(user);

                var cacheEntryOptions = new MemoryCacheEntryOptions()
                    .SetSlidingExpiration(TimeSpan.FromMinutes(5))
                    .SetAbsoluteExpiration(TimeSpan.FromMinutes(15));

                _cache.Set(cacheKey, roles, cacheEntryOptions);
            }

            return roles;
        }
    }
}
