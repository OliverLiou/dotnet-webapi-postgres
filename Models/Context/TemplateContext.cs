namespace DotnetWebapiPostgres.Models.Context;

using DotnetWebapiPostgres.Constants;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

public class TemplateContext(DbContextOptions<TemplateContext> options) : IdentityDbContext<User, Role, string>(options)
{
    //Entities Table
    public DbSet<Table1> Table1 { get; set; } = null!;

    // ChangeLog tables
    public DbSet<ChangeLog> ChangeLog { get; set; } = null!;
    public DbSet<ChangeLogEntry> ChangeLogEntry { get; set; } = null!;
    public DbSet<ChangeLogDetail> ChangeLogDetail { get; set; } = null!;
    public DbSet<ChangeLogEntryRelation> ChangeLogEntryRelation { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // 自訂 Identity User 和 Role 的資料表名稱。
        // Identity 基底類別的欄位無法直接加 [Comment]，在此以 HasComment 設定異動紀錄顯示的中文名稱。
        builder.Entity<User>(entity =>
        {
            entity.ToTable("User");
            entity.Property(user => user.UserName).HasComment("登入帳號");
            entity.Property(user => user.Email).HasComment("Email");
            entity.Property(user => user.PhoneNumber).HasComment("電話號碼");
        });
        builder.Entity<Role>(entity =>
        {
            entity.ToTable("Role");
            entity.Property(role => role.Name).IsRequired();
        });

        //Identity
        builder.Entity<IdentityUserClaim<string>>().ToTable("UserClaim");
        builder.Entity<IdentityUserToken<string>>().ToTable("UserToken");
        builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogin");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("RoleClaim");
        builder.Entity<IdentityUserRole<string>>(entity =>
        {
            entity.ToTable("UserRole", table => table.HasComment("使用者角色"));
            entity.Property(userRole => userRole.UserId).HasComment("使用者");
            entity.Property(userRole => userRole.RoleId).HasComment("角色");
        });

        builder.Entity<User>()
            .HasMany(user => user.Roles)
            .WithMany()
            .UsingEntity<IdentityUserRole<string>>(
                userRole => userRole
                    .HasOne<Role>()
                    .WithMany()
                    .HasForeignKey(item => item.RoleId),
                userRole => userRole
                    .HasOne<User>()
                    .WithMany()
                    .HasForeignKey(item => item.UserId));

        builder.Entity<ChangeLog>(entity =>
        {
            entity.Property(changeLog => changeLog.EditorUserId)
                .IsRequired();
            entity.HasMany(changeLog => changeLog.ChangeLogEntries)
                .WithOne(entry => entry.ChangeLog)
                .HasForeignKey(entry => entry.ChangeLogId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(changeLog => new { changeLog.EditorUserId, changeLog.ExecuteTime });
        });

        builder.Entity<ChangeLogEntry>(entity =>
        {
            entity.HasMany(entry => entry.ChangeLogDetails)
                .WithOne(detail => detail.ChangeLogEntry)
                .HasForeignKey(detail => detail.ChangeLogEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(entry => entry.ChangeLogEntryRelations)
                .WithOne(relation => relation.ChangeLogEntry)
                .HasForeignKey(relation => relation.ChangeLogEntryId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(entry => new { entry.EntityName, entry.EntityKeyJson, entry.ExecuteTime });
        });

        builder.Entity<ChangeLogEntryRelation>(entity =>
        {
            entity.HasKey(relation => new
            {
                relation.ChangeLogEntryId,
                relation.RelatedEntityName,
                relation.RelatedEntityKeyJson
            });
            entity.HasIndex(relation => new
            {
                relation.RelatedEntityName,
                relation.RelatedEntityKeyJson
            });
        });

        // 1. Seed Roles (Admin and User)
        var adminRoleId = "f32f3f98-e6b0-4de2-841d-926c04f14e30";
        var userRoleId = "8d2f33c3-3051-4e78-9ccf-8b9f71c4c1a5";
        builder.Entity<Role>().HasData(
            new Role { Id = adminRoleId, Name = "Admin", NormalizedName = "ADMIN", RoleDesc = "系統管理員", ConcurrencyStamp = adminRoleId },
            new Role { Id = userRoleId, Name = "User", NormalizedName = "USER", RoleDesc = "一般使用者", ConcurrencyStamp = userRoleId }
        );

        // 2. Seed User (admin)
        var adminUserId = "37a7b8e5-7977-4b77-a8a5-dcd7b70bc904"; // GUID shared between User and UserRole
        var adminUser = new User
        {
            Id = adminUserId,
            UserName = "admin",
            NormalizedUserName = "ADMIN",
            Email = "admin@example.com",
            NormalizedEmail = "ADMIN@EXAMPLE.COM",
            EmailConfirmed = true,
            SecurityStamp = "d8b5c92c-5609-4d22-b9cf-bd16cfb48f65",
            ConcurrencyStamp = adminUserId,
            EmployeeName = "System Admin",
            IsActive = true,
            CreatedAt = new DateTime(2026, 6, 22, 0, 0, 0, DateTimeKind.Utc), //避免被 EF Core 自動更新為當前時間
            LastLoginAt = null,
            PasswordHash = "AQAAAAIAAYagAAAAEGr3QbCm8Ad2r3N6jnkqkGYHrwroC3m3DIxpzRqa+9X92bcmb2S6S1gIdWzhYvXgpQ==" //預設密碼 "Admin123!"
        };

        builder.Entity<User>().HasData(adminUser);

        // 3. Seed internal system user for autonomous updates.
        builder.Entity<User>().HasData(new User
        {
            Id = SystemUserConstants.SystemAutoUserId,
            UserName = SystemUserConstants.SystemAutoUserName,
            NormalizedUserName = SystemUserConstants.SystemAutoNormalizedUserName,
            EmployeeName = SystemUserConstants.SystemAutoEmployeeName,
            EmailConfirmed = false,
            SecurityStamp = "00000000-0000-0000-0000-999999999998",
            ConcurrencyStamp = SystemUserConstants.SystemAutoUserId,
            IsActive = false,
            CreatedAt = new DateTime(2026, 6, 22, 0, 0, 0, DateTimeKind.Utc),
            LastLoginAt = null,
            AvatarUrl = null,
            PasswordHash = null
        });

        // 4. Seed 49 test users. There are 51 seeded users, but system_auto is hidden from user lists. //預設密碼 "TestUser321!"
        const string testPasswordHash = "AQAAAAIAAYagAAAAEIwA8cMNuEFYDSy4/7EylKm1rWfWfgi4IVc8YsDh7ZtB9ULuO2U6bhQyAC803SVPKA==";
        var seededUsers = new List<User>();
        var seededUserRoles = new List<IdentityUserRole<string>>();

        for (var index = 1; index <= 49; index++)
        {
            var userId = $"00000000-0000-0000-0000-{index:D12}";
            var userName = $"testuser{index:D2}";
            var normalizedUserName = userName.ToUpperInvariant();

            seededUsers.Add(new User
            {
                Id = userId,
                UserName = userName,
                NormalizedUserName = normalizedUserName,
                Email = $"{userName}@example.com",
                NormalizedEmail = $"{normalizedUserName}@EXAMPLE.COM",
                EmailConfirmed = true,
                SecurityStamp = $"00000000-0000-0000-0000-{(100 + index):D12}",
                ConcurrencyStamp = userId,
                EmployeeName = $"Test User {index:D2}",
                IsActive = true,
                CreatedAt = new DateTime(2026, 6, 22, 0, 0, 0, DateTimeKind.Utc).AddMinutes(index),
                LastLoginAt = null,
                AvatarUrl = null,
                PasswordHash = testPasswordHash
            });

            seededUserRoles.Add(new IdentityUserRole<string>
            {
                UserId = userId,
                RoleId = userRoleId
            });
        }

        builder.Entity<User>().HasData(seededUsers);

        // 5. Seed UserRole (Assign User role to each test user)
        builder.Entity<IdentityUserRole<string>>().HasData(new IdentityUserRole<string>
        {
            UserId = adminUserId,
            RoleId = adminRoleId
        });

        builder.Entity<IdentityUserRole<string>>().HasData(seededUserRoles);

    }
}
