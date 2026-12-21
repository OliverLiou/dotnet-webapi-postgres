namespace DotnetWebapiPostgres.DTOs.Responses.ChangeLog;

/// <summary>
/// 單一欄位的異動明細。
/// </summary>
public class FieldChangeDto
{
    /// <summary>
    /// Entity 屬性名稱。
    /// </summary>
    public string FieldName { get; set; } = string.Empty;

    /// <summary>
    /// 欄位的顯示名稱，取自 EF 的 Comment；未設定時為 <see cref="FieldName"/>。
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// 值的型別，供前端格式化：text、boolean、datetime、number。
    /// 外鍵已轉成主表的顯示名稱，型別為 text。
    /// </summary>
    public string ValueType { get; set; } = ChangeLogValueTypes.Text;

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }
}

/// <summary>
/// 單次異動事件中，某個 Entity 的異動內容。
/// </summary>
public class RelatedTableDto
{
    /// <summary>
    /// Entity 類別名稱。
    /// </summary>
    public string EntityName { get; set; } = string.Empty;

    /// <summary>
    /// Entity 的顯示名稱，取自 EF 的 Comment；未設定時為 <see cref="EntityName"/>。
    /// </summary>
    public string EntityDisplayName { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public List<FieldChangeDto> FieldChanges { get; set; } = [];
}

/// <summary>
/// 一次需求或商務操作產生的異動事件。
/// </summary>
public class ChangeLogEventDto
{
    public string? EditorName { get; set; }

    public string? EditorAvatarUrl { get; set; }

    public DateTime ExecuteTime { get; set; }

    public List<RelatedTableDto> RelatedTables { get; set; } = [];
}

/// <summary>
/// <see cref="FieldChangeDto.ValueType"/> 的可能值。
/// </summary>
public static class ChangeLogValueTypes
{
    public const string Text = "text";
    public const string Boolean = "boolean";
    public const string DateTime = "datetime";
    public const string Number = "number";
}
