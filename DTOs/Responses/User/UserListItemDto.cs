namespace DotnetWebapiPostgres.DTOs.Responses.User
{
    /// <summary>
    /// 使用者列表單筆資料的回應 DTO
    /// </summary>
    public class UserListItemDto
    {
        public string? Id { get; set; }
        public required string UserName { get; set; }
        public string? EmployeeName { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string? PhoneNumber { get; set; }
        public bool IsActive { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? LastLoginAt { get; set; }
        public RoleResponse[] Roles { get; set; } = [];
    }
}
