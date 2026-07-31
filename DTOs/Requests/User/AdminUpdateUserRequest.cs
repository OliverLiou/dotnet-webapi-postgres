using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DotnetWebapiPostgres.DTOs.Requests.User
{
    /// <summary>
    /// 管理員更新使用者基本資料與角色的請求 DTO
    /// </summary>
    public class AdminUpdateUserRequest
    {
        [Required(ErrorMessage = "名稱為必填欄位")]
        public string EmployeeName { get; set; } = string.Empty;

        [JsonRequired]
        public string? Email { get; set; }

        [JsonRequired]
        public string? PhoneNumber { get; set; }

        [JsonRequired]
        public bool IsActive { get; set; }

        [JsonRequired]
        [Required(ErrorMessage = "角色清單為必填欄位")]
        public List<string> Roles { get; set; } = [];
    }
}
