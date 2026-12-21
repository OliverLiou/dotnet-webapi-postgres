using System.ComponentModel.DataAnnotations;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DotnetWebapiPostgres.Models.Entities
{
    /// <summary>
    /// 使用者的實體類別
    /// </summary>
    /// <remarks>
    /// 異動紀錄的欄位中文名稱取自 [Comment]（IdentityUser 基底欄位在 TemplateContext 以 HasComment 設定），
    /// 外鍵指向本表時以 [DisplayColumn] 指定的欄位顯示名稱。
    /// </remarks>
    [Comment("使用者")]
    [DisplayColumn(nameof(EmployeeName))]
    public class User : IdentityUser
    {
        [SkipChangeLog]
        public override string Id
        {
            get => base.Id;
            set => base.Id = value;
        }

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

        [SkipChangeLog]
        public override bool EmailConfirmed
        {
            get => base.EmailConfirmed;
            set => base.EmailConfirmed = value;
        }

        [SkipChangeLog]
        public override bool PhoneNumberConfirmed
        {
            get => base.PhoneNumberConfirmed;
            set => base.PhoneNumberConfirmed = value;
        }

        [SkipChangeLog]
        public override bool TwoFactorEnabled
        {
            get => base.TwoFactorEnabled;
            set => base.TwoFactorEnabled = value;
        }

        [SkipChangeLog]
        public override DateTimeOffset? LockoutEnd
        {
            get => base.LockoutEnd;
            set => base.LockoutEnd = value;
        }

        [SkipChangeLog]
        public override bool LockoutEnabled
        {
            get => base.LockoutEnabled;
            set => base.LockoutEnabled = value;
        }

        [SkipChangeLog]
        public override int AccessFailedCount
        {
            get => base.AccessFailedCount;
            set => base.AccessFailedCount = value;
        }

        [Comment("建立時間")]
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// 最後登入時間。每次登入都會更新，不納入異動紀錄。
        /// </summary>
        [SkipChangeLog]
        [Comment("最後登入時間")]
        public DateTime? LastLoginAt { get; set; } = null;

        [Comment("是否啟用")]
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// 大頭貼相對路徑 (如 /avatars/{userId}_{timestamp}.webp)
        /// </summary>
        [Comment("大頭貼")]
        public string? AvatarUrl { get; set; } = null;

        /// <summary>
        /// 員工名稱
        /// </summary>
        [Comment("員工名稱")]
        public string? EmployeeName { get; set; } = null;

        /// <summary>
        /// 使用者擁有的角色
        /// </summary>
        public ICollection<Role> Roles { get; set; } = [];
    }
}
