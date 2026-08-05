namespace DotnetWebapiPostgres.DTOs.Responses.User
{
    /// <summary>
    /// 角色資料的回應 DTO
    /// </summary>
    public class RoleResponse
    {
        public required string RoleName { get; set; }
        public required string RoleDesc { get; set; }
    }
}