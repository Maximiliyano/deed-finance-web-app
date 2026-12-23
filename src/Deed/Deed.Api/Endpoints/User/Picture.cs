using System.Security.Cryptography;
using System.Text;
using Deed.Application.Auth;
using Deed.Application.Auth.Picture;
using Microsoft.Net.Http.Headers;

namespace Deed.Api.Endpoints.User;

internal sealed class Picture : IEndpoint
{
    public const string Route = "api/users/me/picture";

    private const int VersionLength = 16;

    public static Uri UrlFor(Uri source) =>
        new($"{Route}?v={Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.AbsoluteUri)))[..VersionLength]}", UriKind.Relative);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(Route, async (
            IUser user,
            IProfilePictureService pictures,
            HttpResponse response,
            CancellationToken cancellationToken) =>
        {
            if (user.PictureUrl is null)
            {
                return Results.NotFound();
            }

            var picture = await pictures.GetAsync(user.PictureUrl, cancellationToken);

            if (picture is null)
            {
                return Results.NotFound();
            }

            var data = picture.Data.ToArray();
            var tag = $"\"{Convert.ToHexString(SHA256.HashData(data))[..VersionLength]}\"";

            response.Headers.CacheControl = "private, no-cache";
            response.Headers.Vary = HeaderNames.Cookie;

            return Results.File(data, picture.ContentType, entityTag: new EntityTagHeaderValue(tag));
        })
        .RequireAuthorization()
        .WithTags(nameof(User));
    }
}
