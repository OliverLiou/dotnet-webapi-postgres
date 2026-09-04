using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// 單次商務操作的通用異動紀錄。同一操作（可能跨多個 Entity）共用一列。
    /// </summary>
    public class ChangeLog
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ChangeLogId { get; set; }

        public string EditorUserId { get; set; } = string.Empty;

        public DateTime ExecuteTime { get; set; }

        public ICollection<ChangeLogEntry> ChangeLogEntries { get; set; } = [];
    }
}
