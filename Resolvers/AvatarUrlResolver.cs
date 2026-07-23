using AutoMapper;
using DotnetWebapiPostgres.DTOs.Responses.User;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;

namespace DotnetWebapiPostgres.Resolvers
{
    public sealed class AvatarUrlResolver(IAvatarUrlBuilder avatarUrlBuilder)
        : IValueResolver<User, UserInfoDto, string?>
    {
        private readonly IAvatarUrlBuilder _avatarUrlBuilder = avatarUrlBuilder;

        public string? Resolve(
            User source,
            UserInfoDto destination,
            string? destinationMember,
            ResolutionContext context)
        {
            return _avatarUrlBuilder.Build(source.AvatarUrl);
        }
    }
}
