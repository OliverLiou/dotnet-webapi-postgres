using System.Collections.Generic;
using System.Threading.Tasks;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.DTOs.Requests.User;

namespace DotnetWebapiPostgres.Interfaces
{
    /// <summary>
    /// 使用者業務邏輯服務介面
    /// </summary>
    public interface IUserService
    {
        /// <summary>
        /// AD 登入成功後，建立或更新使用者資料，並更新最後登入時間
        /// </summary>
        /// <param name="userName">使用者帳號</param>
        /// <param name="adUserInfo">AD 查詢到的使用者資訊</param>
        /// <param name="editorUserId">系統操作者 ID</param>
        /// <returns>已建立或更新的 User 實體</returns>
        Task<User> CreateOrUpdateUserOnLoginAsync(string userName, AdUserInfoDto adUserInfo, string editorUserId);

        /// <summary>
        /// 取得系統自主更新專用的內部使用者。
        /// </summary>
        Task<User> GetSystemAutoUserAsync();

        /// <summary>
        /// 更新目前登入使用者的個人資料
        /// </summary>
        Task UpdateMyProfileAsync(string userId, UpdateMyProfileRequest request, string editorUserId);

        /// <summary>
        /// 上傳使用者大頭使用者大頭貼，轉檔為 WebP 並儲存，回傳相對路徑
        /// </summary>
        Task<string> UploadAvatarAsync(string userId, IFormFile file, string editorUserId);

        /// <summary>
        /// 管理員更新使用者基本資料與角色權限
        /// </summary>
        Task UpdateUserByAdminAsync(string userId, AdminUpdateUserRequest request, string editorUserId);

        /// <summary>
        /// 管理員建立本機使用者並指派角色
        /// </summary>
        Task<string> CreateUserByAdminAsync(CreateUserByAdminRequest request, string editorUserId);

        /// <summary>
        /// 更新使用者最後登入時間
        /// </summary>
        Task UpdateLastLoginTimeAsync(User user, string editorUserId);

        /// <summary>
        /// 將 AD 使用者資訊 DTO 對應並轉換為系統的 User 實體
        /// </summary>
        /// <param name="userName">使用者帳號</param>
        /// <param name="adUserInfo">AD 使用者資訊 DTO</param>
        /// <returns>轉換後的 User 實體</returns>
        User MapAdUserInfoToUser(string userName, AdUserInfoDto adUserInfo);

        /// <summary>
        /// 根據使用者名稱取得其角色列表 (支援 Memory Cache 快取)
        /// </summary>
        /// <param name="userName">使用者帳號</param>
        /// <returns>角色名稱列表</returns>
        Task<IList<string>> GetUserRolesByNameAsync(string userName);
    }
}
