using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Identity;

namespace DotnetWebapiPostgres.Models.Entities
{
    /// <summary>
    /// 使用者的實體類別
    /// </summary>
    public class User : IdentityUser
    {
        [SkipChangeLog]
        public override string? PasswordHash
        {
            get => base.PasswordHash;
            set => base.PasswordHash = value;
        }

        [SkipChangeLog]
        public override string? SecurityStamp
        {
            get => base.SecurityStamp;
            set => base.SecurityStamp = value;
        }

        [SkipChangeLog]
        public override string? ConcurrencyStamp
        {
            get => base.ConcurrencyStamp;
            set => base.ConcurrencyStamp = value;
        }

        [SkipChangeLog]
        public override string? NormalizedUserName
        {
            get => base.NormalizedUserName;
            set => base.NormalizedUserName = value;
        }

        [SkipChangeLog]
        public override string? NormalizedEmail
        {
            get => base.NormalizedEmail;
            set => base.NormalizedEmail = value;
        }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastLoginAt { get; set; } = null;

        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 大頭貼相對路徑 (如 /avatars/{userId}_{timestamp}.webp)
        /// </summary>
        public string? AvatarUrl { get; set; } = null;

        /// <summary>
        /// 員工名稱
        /// </summary>
        public string? EmployeeName { get; set; } = null;

        /// <summary>
        /// 使用者擁有的角色
        /// </summary>
        public ICollection<Role> Roles { get; set; } = [];
    }
}
