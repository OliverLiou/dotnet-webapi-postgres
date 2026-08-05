using AutoMapper;
using DotnetWebapiPostgres.DTOs.Requests.Data;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;
using DotnetWebapiPostgres.Resolvers;

namespace DotnetWebapiPostgres
{
    public class AutoMapping : Profile
    {
        public AutoMapping()
        {
            #region  --Model--
            CreateMap<Table1Request, Table1>();
            CreateMap<Table1, Table1Response>();
            CreateMap<Role, RoleResponse>()
                .ForMember(
                    destination => destination.RoleName,
                    options => options.MapFrom(source => source.Name));
            CreateMap<User, UserInfoDto>()
                .ForMember(
                    destination => destination.RoleDescs,
                    options => options.MapFrom(source => source.Roles.Select(role => role.RoleDesc)))
                .ForMember(
                    destination => destination.AvatarUrl,
                    options => options.MapFrom<AvatarUrlResolver<UserInfoDto>>());
            CreateMap<User, UserListItemDto>()
                .ForMember(
                    destination => destination.AvatarUrl,
                    options => options.MapFrom<AvatarUrlResolver<UserListItemDto>>());

            // CreateMap<, >().ReverseMap();
            #endregion

            #region  --ModelLog--
            CreateMap<Table1, Table1Log>().ReverseMap();
            CreateMap<User, UserLog>().ReverseMap();
            CreateMap<Microsoft.AspNetCore.Identity.IdentityUserRole<string>, UserRoleLog>().ReverseMap();
            #endregion
        }
    }
}
