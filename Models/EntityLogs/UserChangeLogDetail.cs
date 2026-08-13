using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using DotnetWebapiPostgres.Interfaces;

namespace DotnetWebapiPostgres.Models.EntityLogs
{
    /// <summary>
    /// User 單一欄位的異動明細。
    /// </summary>
    public class UserChangeLogDetail : IChangeLogDetailInterface
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int UserChangeLogDetailId { get; set; }

        public int UserChangeLogId { get; set; }

        public string FieldName { get; set; } = string.Empty;

        public string? OldValue { get; set; }

        public string? NewValue { get; set; }

        public UserChangeLog ChangeLog { get; set; } = null!;
    }
}
