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
/// 同一次操作中，其他被異動的 Entity 摘要（跨表追蹤）。
/// </summary>
public class RelatedTableDto
{
    public string EntityName { get; set; } = string.Empty;

    public string EntityKey { get; set; } = string.Empty;

    public string Action { get; set; } = string.Empty;

    public int FieldCount { get; set; }
}

/// <summary>
/// 單一 Entity 的一次異動紀錄。
/// </summary>
public class ChangeLogEntryDto
{
    public string EditorName { get; set; } = string.Empty;

    public DateTime ExecuteTime { get; set; }

    public string Action { get; set; } = string.Empty;

    public List<FieldChangeDto> FieldChanges { get; set; } = [];

    public List<RelatedTableDto> RelatedTables { get; set; } = [];
}

/// <summary>
/// 依 EntityId 撈出的異動歷史。
/// </summary>
public class ChangeLogHistoryDto
{
    public List<ChangeLogEntryDto> Entries { get; set; } = [];
}
