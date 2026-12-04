using Deed.Api.Extensions;
using Deed.Application.Auth;
using Deed.Domain.Constants;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Api.Middlewares;

internal sealed class ActingAsMiddleware(
    RequestDelegate next,
    ILogger<ActingAsMiddleware> logger)
{
    private const int MaxUserIdLength = 256;

    private static readonly PathString AuthPath = new("/api/auth");

    public async Task InvokeAsync(
        HttpContext context,
        IUser user,
        IUserDirectoryRepository directory)
    {
        var header = context.Request.Headers[AuthConstants.ActingAsHeader].ToString().Trim();

        if (header.Length == 0 || !user.IsAuthenticated || context.Request.Path.StartsWithSegments(AuthPath))
        {
            await next(context);
            return;
        }

        if (!user.IsAdmin)
        {
            await RejectAsync(context, DomainErrors.Acting.Forbidden);
            return;
        }

        if (header.Length > MaxUserIdLength || header == SystemUser.Name)
        {
            await RejectAsync(context, DomainErrors.Acting.Invalid);
            return;
        }

        if (header != user.ActorId)
        {
            if (!await directory.ExistsAsync(header, context.RequestAborted))
            {
                await RejectAsync(context, DomainErrors.Acting.NotFound);
                return;
            }

            context.Items[AuthConstants.ActingAsItemKey] = header;

            if (!HttpMethods.IsGet(context.Request.Method))
            {
                logger.LogWarning(
                    "Admin {Admin} acts as {User}: {Method} {Path}",
                    user.ActorId,
                    header,
                    context.Request.Method,
                    context.Request.Path.Value);
            }
        }

        await next(context);
    }

    private static Task RejectAsync(
        HttpContext context,
        Error error)
        => ResultExtensions.ToProblemDetails([error]).ExecuteAsync(context);
}
