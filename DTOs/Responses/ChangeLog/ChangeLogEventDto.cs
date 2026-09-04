namespace DotnetWebapiPostgres.DTOs.Responses.ChangeLog;

/// <summary>
/// 單一欄位的異動明細。
/// </summary>
public class FieldChangeDto
{
    public string FieldName { get; set; } = string.Empty;

    public string? OldValue { get; set; }

    public string? NewValue { get; set; }
}

/// <summary>
/// 單次異動事件中，某個 Entity 的異動內容。
/// </summary>
public class RelatedTableDto
{
    public string EntityName { get; set; } = string.Empty;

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
