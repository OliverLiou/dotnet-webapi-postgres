using System.ComponentModel.DataAnnotations;

namespace DotnetWebapiPostgres.Validation;

/// <summary>
/// 驗證密碼是否符合系統密碼規則。
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class PasswordPolicyAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        var errors = PasswordPolicy.GetValidationErrors(value as string);
        return errors.Count == 0
            ? ValidationResult.Success
            : new ValidationResult(string.Join("；", errors));
    }
}
