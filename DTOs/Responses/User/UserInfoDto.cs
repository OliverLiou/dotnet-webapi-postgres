using System.Collections.Generic;

namespace DotnetWebapiPostgres.DTOs.Responses.User
{
    public class UserInfoDto
    {
        public string? Id { get; set; }
        public required string UserName { get; set; }
        public string? EmployeeName { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string? PhoneNumber { get; set; } = null;
        public bool IsActive { get; set; } = false;
        public string  CreatedAt { get; set; }
        public string? LastLoginAt { get; set; }
        
        public List<string>? RoleNames { get; set; }
    }
}


