using AutoMapper;
using DotnetWebapiPostgres.DTOs.Requests.Data;
using DotnetWebapiPostgres.DTOs.Responses.Data;
using DotnetWebapiPostgres.Models.Entities;
using DotnetWebapiPostgres.Models.EntityLogs;

namespace DotnetWebapiPostgres
{
    public class AutoMapping : Profile
    {
        public AutoMapping()
        {
            #region  --Model--
            CreateMap<Table1Request, Table1>();
            CreateMap<Table1, Table1Response>();
            CreateMap<User, UserResponse>();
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
