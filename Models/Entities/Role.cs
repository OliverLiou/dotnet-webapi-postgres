using DotnetWebapiPostgres.Models.EntityLogs;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;

namespace DotnetWebapiPostgres.Models.Entities
{
    /// <summary>
    /// 角色資料表
    /// </summary>
    public class Role : IdentityRole
    {
        [SkipChangeLog]
        public override string? ConcurrencyStamp
        {
            get => base.ConcurrencyStamp;
            set => base.ConcurrencyStamp = value;
        }

        [SkipChangeLog]
        public override string? NormalizedName
        {
            get => base.NormalizedName;
            set => base.NormalizedName = value;
        }

        /// <summary>
        /// 角色名稱
        /// </summary>
        [AllowNull]
        public override required string Name
        {
            get => base.Name!;
            set => base.Name = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// 角色描述
        /// </summary>
        [MaxLength(50)]
        public required string RoleDesc { get; set; }
    }
}
