using DotnetWebapiPostgres.Interfaces;
using Microsoft.AspNetCore.Http.Extensions;

namespace DotnetWebapiPostgres.Services
{
    public sealed class AvatarUrlBuilder(IHttpContextAccessor httpContextAccessor) : IAvatarUrlBuilder
    {
        private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

        public string? Build(string? avatarUrl)
        {
            if (string.IsNullOrWhiteSpace(avatarUrl))
            {
                return null;
            }

            if (Uri.TryCreate(avatarUrl, UriKind.Absolute, out var absoluteUri)
                && (absoluteUri.Scheme == Uri.UriSchemeHttp || absoluteUri.Scheme == Uri.UriSchemeHttps))
            {
                return avatarUrl;
            }

            var request = _httpContextAccessor.HttpContext?.Request;
            if (request == null || !request.Host.HasValue)
            {
                return avatarUrl;
            }

            var avatarPath = avatarUrl.StartsWith('/')
                ? new PathString(avatarUrl)
                : new PathString($"/{avatarUrl}");

            return UriHelper.BuildAbsolute(
                request.Scheme,
                request.Host,
                request.PathBase,
                avatarPath);
        }
    }
}
