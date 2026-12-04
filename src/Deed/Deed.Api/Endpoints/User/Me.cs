using Deed.Application.Auth;
using Deed.Application.UserSettings.Queries.Get;
using Deed.Application.UserSettings.Responses;
using MediatR;

namespace Deed.Api.Endpoints.User;

internal sealed class Me : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/me", async (IUser user, ISender sender) =>
        {
            var userSettingRetrievalResult = await sender.Send(new GetUserSettingsQuery(user.Id));
            UserSettingsResponse? userSettings = userSettingRetrievalResult.Value;

            return Results.Ok(new UserResponse(
                user.ActorId,
                user.Email,
                user.IsEmailVerified,
                user.Name,
                user.Roles,
                user.PictureUrl is null ? null : Picture.UrlFor(user.PictureUrl),
                userSettings));
        })
        .RequireAuthorization()
        .WithTags(nameof(User));
    }
}
