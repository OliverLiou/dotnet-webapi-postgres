using System.ComponentModel.DataAnnotations;
using DotnetWebapiPostgres.Validation;

namespace DotnetWebapiPostgres.DTOs.Requests.User;

/// <summary>
/// 管理員建立本機使用者的請求 DTO。
/// </summary>
public class CreateUserByAdminRequest : AdminUpdateUserRequest, IValidatableObject
{
    [Required(ErrorMessage = "帳號為必填欄位")]
    [StringLength(256, ErrorMessage = "帳號長度不可超過 256 個字元")]
    public required string UserName { get; set; }

    [Required(ErrorMessage = "密碼為必填欄位")]
    [PasswordPolicy]
    public required string Password { get; set; }

    [Required(ErrorMessage = "確認密碼為必填欄位")]
    [Compare(nameof(Password), ErrorMessage = "密碼與確認密碼不一致")]
    public required string PasswordConfirm { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Roles is null || Roles.Count == 0)
        {
            yield return new ValidationResult(
                "建立使用者時至少須指定一個角色",
                [nameof(Roles)]);
        }
    }
}
