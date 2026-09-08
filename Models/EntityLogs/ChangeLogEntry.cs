using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// 單次異動操作中，對某一個 Entity 的異動紀錄。
    /// </summary>
    public class ChangeLogEntry
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ChangeLogEntryId { get; set; }

        public int ChangeLogId { get; set; }

        public string EntityName { get; set; } = string.Empty;

        public string Action { get; set; } = string.Empty;

        public string EntityKeyJson { get; set; } = string.Empty;

        public DateTime ExecuteTime { get; set; }

        public ChangeLog ChangeLog { get; set; } = null!;

        public ICollection<ChangeLogDetail> ChangeLogDetails { get; set; } = [];

        public ICollection<ChangeLogEntryRelation> ChangeLogEntryRelations { get; set; } = [];
    }
}
