using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// User 的單次異動操作。
    /// </summary>
    public class UserChangeLog : IChangeLogWithDetails<UserChangeLogDetail>
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int UserChangeLogId { get; set; }

        public string UserId { get; set; } = string.Empty;

        public string Action { get; set; } = string.Empty;

        public DateTime ExecuteTime { get; set; }

        public string EditorName { get; set; } = string.Empty;

        public ICollection<UserChangeLogDetail> Details { get; set; } = [];
    }
}
