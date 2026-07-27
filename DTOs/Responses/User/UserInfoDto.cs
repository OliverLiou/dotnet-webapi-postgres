namespace DotnetWebapiPostgres.DTOs.Responses.User
{
    public class UserInfoDto
    {
        public string? Id { get; set; }
        public string? EmployeeName { get; set; }
        public string? PhoneNumber { get; set; } = null;
        public string Email { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string CreatedAt { get; set; } = string.Empty;
        public string[] RoleDescs { get; set; } = [];
    }
}
