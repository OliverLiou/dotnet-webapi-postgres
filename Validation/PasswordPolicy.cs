namespace DotnetWebapiPostgres.Validation;

/// <summary>
/// 本機帳號密碼規則。
/// </summary>
public static class PasswordPolicy
{
    public const int MinimumLength = 8;
    public const int MaximumLength = 20;

    /// <summary>
    /// 取得密碼不符合規則的原因。
    /// </summary>
    public static IReadOnlyList<string> GetValidationErrors(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return ["密碼為必填欄位"];
        }

        var errors = new List<string>();

        if (password.Length is < MinimumLength or > MaximumLength)
        {
            errors.Add($"密碼長度須為 {MinimumLength}-{MaximumLength} 個字元");
        }

        if (!password.Any(character => character is >= 'A' and <= 'Z' or >= 'a' and <= 'z'))
        {
            errors.Add("密碼至少須包含一個英文字母");
        }

        if (!password.Any(character => !char.IsLetterOrDigit(character) && !char.IsWhiteSpace(character)))
        {
            errors.Add("密碼至少須包含一個特殊符號");
        }

        return errors;
    }
}
