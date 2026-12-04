using Deed.Api.Extensions;
using Deed.Api.Middlewares;
using Deed.Application.Abstractions.Caching;
using Deed.Application.Auth;
using Deed.Application.UserDevices.Commands.Record;
using Deed.Application.UserSettings.Queries.Get;
using Deed.Application.UserSettings.Responses;
using Deed.Domain.Errors;
using MediatR;
using Serilog;

namespace Deed.Api.Endpoints.User;

internal sealed class Me : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/me", async (HttpContext context, IUser user, ISender sender, ICacheService cacheService) =>
        {
            if (user.Id is null)
            {
                return Results.InternalServerError(DomainErrors.Anonymous.NameInvalid);
            }

            if (!user.IsImpersonating)
            {
                await RecordDeviceAsync(context, sender);
            }

            var userSettingRetrievalResult = await sender.Send(new GetUserSettingsQuery(user.Id));
            UserSettingsResponse? userSettings = userSettingRetrievalResult.Value;

            return Results.Ok(new UserResponse(
                user.ActorId,
                user.Email,
                user.IsEmailVerified,
                user.Name,
                user.Roles,
                user.PictureUrl is null ? null : new Uri(Picture.Route, UriKind.Relative),
                userSettings));
        })
        .RequireAuthorization()
        .WithTags(nameof(User));
    }

    private static async Task RecordDeviceAsync(
        HttpContext context,
        ISender sender)
    {
        try
        {
            var deviceId = DeviceCookie.ReadOrIssue(context);

            await sender.Send(
                new RecordUserDeviceCommand(
                    deviceId,
                    context.Request.Headers.UserAgent.ToString(),
                    ClientAddress.Resolve(context)),
                context.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Recording the user device failed");
        }
    }
}
