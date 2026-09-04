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
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.DTOs.Requests.User;
using DotnetWebapiPostgres.Settings;
using DotnetWebapiPostgres.Constants;

namespace DotnetWebapiPostgres.Services
{
    /// <summary>
    /// 使用者業務邏輯服務實作
    /// </summary>
    public class UserService(
        IAuthService authService,
        IRepositoryService<User> userRepository,
        UserManager<User> userManager,
        RoleManager<Role> roleManager,
        IRepositoryService<IdentityUserRole<string>> userRoleRepository,
        TemplateContext context,
        IMemoryCache memoryCache,
        IOptions<AvatarSettings> avatarOptions) : IUserService
    {
        private readonly IAuthService _authService = authService;
        private readonly IRepositoryService<User>
            _userRepository = userRepository;
        private readonly UserManager<User> _userManager = userManager;
        private readonly RoleManager<Role> _roleManager = roleManager;
        private readonly IRepositoryService<
            IdentityUserRole<string>> _userRoleRepository = userRoleRepository;
        private readonly TemplateContext _context = context;
        private readonly IMemoryCache _cache = memoryCache;
        private readonly AvatarSettings _avatarSettings = avatarOptions.Value;

        /// <summary>
        /// AD 登入成功後，建立或更新使用者資料，並更新最後登入時間
        /// </summary>
        public async Task<User> CreateOrUpdateUserOnLoginAsync(string userName, AdUserInfoDto adUserInfo, string editorUserId)
        {
            // 1. 查詢 DB 是否已有該使用者
            var user = await _authService.GetUserByUserNameAsync(userName);

            // 2. 如果沒有，建立新使用者實體 (使用對應方法)
            user ??= MapAdUserInfoToUser(userName, adUserInfo);

            // 3. 更新最後登入時間
            user.LastLoginAt = DateTime.UtcNow;

            // 4. 呼叫 Repository 儲存實體
            await _userRepository.SaveSingleDataAsync(user, editorUserId);

            return user;
        }

        /// <summary>
        /// 取得系統自主更新專用的內部使用者。
        /// </summary>
        public async Task<User> GetSystemAutoUserAsync()
        {
            return await _userManager.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(user => user.Id == SystemUserConstants.SystemAutoUserId)
                ?? throw new InvalidOperationException("找不到 system_auto 系統使用者");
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
        /// 更新目前登入使用者的個人資料
        /// </summary>
        public async Task UpdateMyProfileAsync(string userId, UpdateMyProfileRequest request, string editorUserId)
        {
            var user = await _userRepository.GetDataWithIdAsync([userId])
                ?? throw new KeyNotFoundException("查無此使用者");

            user.EmployeeName = request.EmployeeName;
            user.PhoneNumber = request.PhoneNumber;

            await _userRepository.SaveSingleDataAsync(user, editorUserId);
        }

        /// <summary>
        /// 上傳使用者大頭貼：驗證檔案大小/副檔名，轉檔為 WebP 儲存至外部目錄，更新 User.AvatarUrl，回傳相對路徑
        /// </summary>
        public async Task<string> UploadAvatarAsync(string userId, IFormFile file, string editorUserId)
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
            await _userRepository.SaveSingleDataAsync(user, editorUserId);

            return relativePath;
        }

        /// <summary>
        /// 管理員建立本機使用者並指派角色
        /// </summary>
        public async Task<string> CreateUserByAdminAsync(CreateUserByAdminRequest request, string editorUserId)
        {
            if (string.IsNullOrWhiteSpace(request.UserName))
            {
                throw new ArgumentException("帳號不可為空");
            }

            if (!string.Equals(request.Password, request.PasswordConfirm, StringComparison.Ordinal))
            {
                throw new ArgumentException("密碼與確認密碼不一致");
            }

            var userName = request.UserName.Trim();
            if (await _userManager.FindByNameAsync(userName) != null)
            {
                throw new ArgumentException($"帳號 {userName} 已存在");
            }

            var email = request.Email?.Trim();
            var normalizedEmail = email == null
                ? null
                : _userManager.NormalizeEmail(email);

            if (normalizedEmail != null
                && await _userManager.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail))
            {
                throw new ArgumentException($"Email {email} 已被使用");
            }

            var requestedRoles = NormalizeRequestedRoles(request.Roles, requireAtLeastOne: true);
            var roleMap = await GetRoleMapAsync(requestedRoles);
            var user = new User
            {
                UserName = userName,
                EmployeeName = request.EmployeeName,
                Email = email,
                PhoneNumber = request.PhoneNumber,
                IsActive = request.IsActive,
                CreatedAt = DateTime.UtcNow,
                LastLoginAt = null
            };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            using var changeLogScope = ChangeLogScope.Begin();
            try
            {
                var createResult = await _userManager.CreateAsync(user, request.Password);
                if (!createResult.Succeeded)
                {
                    var errorMessage = string.Join(
                        "；",
                        createResult.Errors
                            .Select(error => error.Description)
                            .Distinct());
                    throw new ArgumentException(errorMessage);
                }

                await _userRepository.CreateChangeLogAsync(user, editorUserId);

                var userRoles = requestedRoles
                    .Select(roleName => new IdentityUserRole<string>
                    {
                        UserId = user.Id,
                        RoleId = roleMap[roleName]
                    })
                    .ToList();
                await _userRoleRepository.SaveMultipleDataAsync(userRoles, editorUserId);

                await transaction.CommitAsync();
                return user.Id;
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        /// <summary>
        /// 管理員更新使用者基本資料與角色權限
        /// </summary>
        public async Task UpdateUserByAdminAsync(string userId, AdminUpdateUserRequest request, string editorUserId)
        {
            var user = await _userRepository.GetDataWithIdAsync([userId])
                ?? throw new KeyNotFoundException("查無此使用者");

            var requestedRoles = NormalizeRequestedRoles(request.Roles, requireAtLeastOne: false);
            var currentRoles = await _userManager.GetRolesAsync(user);
            var allRequiredRoleNames = requestedRoles
                .Union(currentRoles, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var roleMap = await GetRoleMapAsync(allRequiredRoleNames);

            var rolesToAddNames = requestedRoles
                .Except(currentRoles, StringComparer.OrdinalIgnoreCase)
                .ToList();
            var rolesToRemoveNames = currentRoles
                .Except(requestedRoles, StringComparer.OrdinalIgnoreCase)
                .ToList();

            using var transaction = await _context.Database.BeginTransactionAsync();
            using var changeLogScope = ChangeLogScope.Begin();
            try
            {
                user.EmployeeName = request.EmployeeName;
                user.Email = request.Email;
                user.NormalizedEmail = request.Email == null
                    ? null
                    : _userManager.NormalizeEmail(request.Email);
                user.PhoneNumber = request.PhoneNumber;
                user.IsActive = request.IsActive;
                await _userRepository.SaveSingleDataAsync(user, editorUserId);

                foreach (var name in rolesToRemoveNames)
                {
                    if (roleMap.TryGetValue(name, out var roleId))
                    {
                        await _userRoleRepository.DeleteSingleDataAsync([userId, roleId], editorUserId);
                    }
                }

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
                    await _userRoleRepository.SaveMultipleDataAsync(userRolesToAdd, editorUserId);
                }

                await transaction.CommitAsync();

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

        private static List<string> NormalizeRequestedRoles(List<string>? roles, bool requireAtLeastOne)
        {
            if (roles == null)
            {
                throw new ArgumentException("角色清單為必填欄位");
            }

            if (roles.Any(string.IsNullOrWhiteSpace))
            {
                throw new ArgumentException("角色名稱不可為空");
            }

            var normalizedRoles = roles
                .Select(role => role.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (requireAtLeastOne && normalizedRoles.Count == 0)
            {
                throw new ArgumentException("建立使用者時至少須指定一個角色");
            }

            return normalizedRoles;
        }

        private async Task<Dictionary<string, string>> GetRoleMapAsync(IReadOnlyCollection<string> roleNames)
        {
            if (roleNames.Count == 0)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var normalizedRoleNames = roleNames
                .Select(_roleManager.NormalizeKey)
                .Where(name => name != null)
                .ToList();
            var rolesInDb = await _roleManager.Roles
                .Where(role => normalizedRoleNames.Contains(role.NormalizedName))
                .ToListAsync();
            var roleMap = rolesInDb.ToDictionary(
                role => role.Name,
                role => role.Id,
                StringComparer.OrdinalIgnoreCase);
            var invalidRoles = roleNames
                .Where(roleName => !roleMap.ContainsKey(roleName))
                .ToList();

            if (invalidRoles.Count > 0)
            {
                throw new ArgumentException($"找不到角色: {string.Join(", ", invalidRoles)}");
            }

            return roleMap;
        }

        /// <summary>
        /// 更新使用者最後登入時間
        /// </summary>
        public async Task UpdateLastLoginTimeAsync(User user, string editorUserId)
        {
            user.LastLoginAt = DateTime.UtcNow;
            await _userRepository.SaveSingleDataAsync(user, editorUserId);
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
