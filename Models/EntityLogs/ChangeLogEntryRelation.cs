namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// 異動項目所關聯 Entity 的識別資訊。
    /// </summary>
    public class ChangeLogEntryRelation
    {
        public int ChangeLogEntryId { get; set; }

        public string RelatedEntityName { get; set; } = string.Empty;

        public string RelatedEntityKeyJson { get; set; } = string.Empty;

        public ChangeLogEntry ChangeLogEntry { get; set; } = null!;
    }
}
