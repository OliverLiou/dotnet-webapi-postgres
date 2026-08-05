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
