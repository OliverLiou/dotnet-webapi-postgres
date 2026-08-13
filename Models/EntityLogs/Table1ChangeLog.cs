using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// Table1 的單次異動操作。
    /// </summary>
    public class Table1ChangeLog : IChangeLogWithDetails<Table1ChangeLogDetail>
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Table1ChangeLogId { get; set; }

        public int Table1Id { get; set; }

        public string Action { get; set; } = string.Empty;

        public DateTime ExecuteTime { get; set; }

        public string EditorName { get; set; } = string.Empty;

        public ICollection<Table1ChangeLogDetail> Details { get; set; } = [];
    }
}
