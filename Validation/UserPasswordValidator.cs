using DotnetWebapiPostgres.Models.Entities;
using Microsoft.AspNetCore.Identity;

namespace DotnetWebapiPostgres.Validation;

/// <summary>
/// 在 Identity 建立或變更密碼時套用系統密碼規則。
/// </summary>
public sealed class UserPasswordValidator : IPasswordValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(user);

        var errors = PasswordPolicy.GetValidationErrors(password)
            .Select((description, index) => new IdentityError
            {
                Code = $"PasswordPolicy{index + 1}",
                Description = description
            })
            .ToArray();

        return Task.FromResult(errors.Length == 0
            ? IdentityResult.Success
            : IdentityResult.Failed(errors));
    }
}
