using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// Table1 單一欄位的異動明細。
    /// </summary>
    public class Table1ChangeLogDetail : IChangeLogDetailInterface
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Table1ChangeLogDetailId { get; set; }

        public int Table1ChangeLogId { get; set; }

        public string FieldName { get; set; } = string.Empty;

        public string? OldValue { get; set; }

        public string? NewValue { get; set; }

        public Table1ChangeLog ChangeLog { get; set; } = null!;
    }
}
