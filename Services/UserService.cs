using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Processing;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Context;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.DTOs.Requests.User;
using DotnetWebapiPostgres.Settings;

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
        IMemoryCache memoryCache,
        IOptions<AvatarSettings> avatarOptions) : IUserService
    {
        private readonly IAuthService _authService = authService;
        private readonly IRepositoryService<User, UserLog> _userRepository = userRepository;
        private readonly UserManager<User> _userManager = userManager;
        private readonly RoleManager<Role> _roleManager = roleManager;
        private readonly IRepositoryService<IdentityUserRole<string>, UserRoleLog> _userRoleRepository = userRoleRepository;
        private readonly TemplateContext _context = context;
        private readonly IMemoryCache _cache = memoryCache;
        private readonly AvatarSettings _avatarSettings = avatarOptions.Value;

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
        /// 上傳使用者大頭貼：驗證檔案大小/副檔名，轉檔為 WebP 儲存至外部目錄，更新 User.AvatarUrl，回傳相對路徑
        /// </summary>
        public async Task<string> UploadAvatarAsync(string userId, IFormFile file, string editorName)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("未選擇檔案或檔案為空");

            if (file.Length > _avatarSettings.MaxFileSizeBytes)
                throw new ArgumentException($"檔案大小超過限制 (上限 {_avatarSettings.MaxFileSizeBytes / 1024 / 1024} MB)");

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!_avatarSettings.AllowedExtensions.Contains(extension))
                throw new ArgumentException($"不支援的副檔名 {extension}，僅支援 {string.Join(", ", _avatarSettings.AllowedExtensions)}");

            var user = await _userRepository.GetDataWithIdAsync([userId])
                ?? throw new KeyNotFoundException("查無此使用者");

            // 解析儲存目錄的絕對路徑 (相對於 ContentRoot)
            var contentRoot = AppContext.BaseDirectory;
            // AppContext.BaseDirectory 為 bin/Debug/net10.0，取上三層回到專案根目錄
            var projectRoot = Path.GetFullPath(Path.Combine(contentRoot, "..", "..", ".."));
            var storageRoot = Path.GetFullPath(Path.Combine(projectRoot, _avatarSettings.StoragePath));
            Directory.CreateDirectory(storageRoot);

            // 產生檔名：{userId}_{timestamp}.webp
            var fileName = $"{userId}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.webp";
            var fullPath = Path.Combine(storageRoot, fileName);

            // 用 ImageSharp 載入並轉存為 WebP
            using (var inputStream = file.OpenReadStream())
            using (var image = Image.Load(inputStream))
            {
                image.Mutate(ctx => ctx.Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Max,
                    Size = new Size(512, 512)
                }));

                await image.SaveAsync(fullPath, new WebpEncoder { Quality = 80 });
            }

            // 刪除舊的大頭貼檔案 (避免檔案累積)
            if (!string.IsNullOrEmpty(user.AvatarUrl))
            {
                var oldFileName = Path.GetFileName(user.AvatarUrl);
                var oldFullPath = Path.Combine(storageRoot, oldFileName);
                if (File.Exists(oldFullPath) && oldFileName != fileName)
                {
                    try { File.Delete(oldFullPath); } catch { /* 忽略刪除失敗 */ }
                }
            }

            var relativePath = $"{_avatarSettings.RequestPath}/{fileName}";
            user.AvatarUrl = relativePath;
            await _userRepository.SaveSingleDataAsync(user, editorName);

            return relativePath;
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
