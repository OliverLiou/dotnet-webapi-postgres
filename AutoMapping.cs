using AutoMapper;
using DotnetWebapiPostgres.DTOs.Requests.Data;
using DotnetWebapiPostgres.DTOs.Responses.ChangeLog;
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
            CreateMap<ChangeLogDetail, FieldChangeDto>();
            CreateMap<ChangeLogEntry, RelatedTableDto>()
                .ForMember(
                    destination => destination.FieldChanges,
                    options => options.MapFrom(source => source.ChangeLogDetails));
            CreateMap<ChangeLog, ChangeLogEventDto>()
                .ForMember(
                    destination => destination.EditorName,
                    options => options.Ignore())
                .ForMember(
                    destination => destination.EditorAvatarUrl,
                    options => options.Ignore())
                .ForMember(
                    destination => destination.RelatedTables,
                    options => options.MapFrom(source => source.ChangeLogEntries
                        .OrderBy(entry => entry.ExecuteTime)
                        .ThenBy(entry => entry.ChangeLogEntryId)));

            // CreateMap<, >().ReverseMap();
            #endregion

        }
    }
}
