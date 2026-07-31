using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace DotnetWebapiPostgres.DTOs.Requests.User
{
    /// <summary>
    /// 更新目前登入使用者個人資料的請求 DTO
    /// </summary>
    public class UpdateMyProfileRequest
    {
        [Required(ErrorMessage = "名稱為必填欄位")]
        public string EmployeeName { get; set; } = string.Empty;

        [JsonRequired]
        public string? PhoneNumber { get; set; }
    }
}
