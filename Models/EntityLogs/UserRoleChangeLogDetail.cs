using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// UserRole 單一欄位的異動明細。
    /// </summary>
    public class UserRoleChangeLogDetail : IChangeLogDetailInterface
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int UserRoleChangeLogDetailId { get; set; }

        public int UserRoleChangeLogId { get; set; }

        public string FieldName { get; set; } = string.Empty;

        public string? OldValue { get; set; }

        public string? NewValue { get; set; }

        public UserRoleChangeLog ChangeLog { get; set; } = null!;
    }
}
