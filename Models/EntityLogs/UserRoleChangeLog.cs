using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// UserRole 的單次異動操作。
    /// </summary>
    public class UserRoleChangeLog : IChangeLogWithDetails<UserRoleChangeLogDetail>
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int UserRoleChangeLogId { get; set; }

        public string UserId { get; set; } = string.Empty;

        public string RoleId { get; set; } = string.Empty;

        public string Action { get; set; } = string.Empty;

        public DateTime ExecuteTime { get; set; }

        public string EditorName { get; set; } = string.Empty;

        public ICollection<UserRoleChangeLogDetail> Details { get; set; } = [];
    }
}
