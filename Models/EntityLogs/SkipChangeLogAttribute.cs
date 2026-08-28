namespace DotnetWebapiPostgres.Models.EntityLogs;

/// <summary>
/// 標記在屬性上，表示該欄位不納入 changelog 追蹤。
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class SkipChangeLogAttribute : Attribute;
