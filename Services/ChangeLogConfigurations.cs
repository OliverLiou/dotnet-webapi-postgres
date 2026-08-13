using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.AspNetCore.Identity;

namespace DotnetWebapiPostgres.Services
{
    public class Table1ChangeLogConfiguration : IChangeLogConfiguration<Table1, Table1ChangeLog>
    {
        public IReadOnlyList<ChangeLogField<Table1>> Fields { get; } =
        [
            new(nameof(Table1.Column1), entity => entity.Column1)
        ];

        public void SetEntityId(Table1 entity, Table1ChangeLog changeLog)
        {
            changeLog.Table1Id = entity.Table1Id;
        }
    }

    public class UserChangeLogConfiguration : IChangeLogConfiguration<User, UserChangeLog>
    {
        public IReadOnlyList<ChangeLogField<User>> Fields { get; } =
        [
            new(nameof(User.UserName), entity => entity.UserName),
            new(nameof(User.EmployeeName), entity => entity.EmployeeName),
            new(nameof(User.Email), entity => entity.Email),
            new(nameof(User.PhoneNumber), entity => entity.PhoneNumber),
            new(nameof(User.IsActive), entity => entity.IsActive),
            new(nameof(User.AvatarUrl), entity => entity.AvatarUrl),
            new(nameof(User.LastLoginAt), entity => entity.LastLoginAt)
        ];

        public void SetEntityId(User entity, UserChangeLog changeLog)
        {
            changeLog.UserId = entity.Id;
        }
    }

    public class UserRoleChangeLogConfiguration
        : IChangeLogConfiguration<IdentityUserRole<string>, UserRoleChangeLog>
    {
        public IReadOnlyList<ChangeLogField<IdentityUserRole<string>>> Fields { get; } =
        [
            new(nameof(IdentityUserRole<string>.UserId), entity => entity.UserId),
            new(nameof(IdentityUserRole<string>.RoleId), entity => entity.RoleId)
        ];

        public void SetEntityId(
            IdentityUserRole<string> entity,
            UserRoleChangeLog changeLog)
        {
            changeLog.UserId = entity.UserId;
            changeLog.RoleId = entity.RoleId;
        }
    }
}
