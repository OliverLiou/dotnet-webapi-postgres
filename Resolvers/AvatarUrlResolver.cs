using AutoMapper;
using DotnetWebapiPostgres.Interfaces;
using DotnetWebapiPostgres.Models.Entities;

namespace DotnetWebapiPostgres.Resolvers
{
    public sealed class AvatarUrlResolver<TDestination>(IAvatarUrlBuilder avatarUrlBuilder)
        : IValueResolver<User, TDestination, string?>
    {
        private readonly IAvatarUrlBuilder _avatarUrlBuilder = avatarUrlBuilder;

        public string? Resolve(
            User source,
            TDestination destination,
            string? destinationMember,
            ResolutionContext context)
        {
            return _avatarUrlBuilder.Build(source.AvatarUrl);
        }
    }
}
