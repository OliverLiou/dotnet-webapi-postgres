using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// 單一 Entity 異動中的單一欄位異動明細。
    /// </summary>
    public class ChangeLogDetail
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ChangeLogDetailId { get; set; }

        public int ChangeLogEntryId { get; set; }

        public string FieldName { get; set; } = string.Empty;

        public string? OldValue { get; set; }

        public string? NewValue { get; set; }

        public ChangeLogEntry ChangeLogEntry { get; set; } = null!;
    }
}
