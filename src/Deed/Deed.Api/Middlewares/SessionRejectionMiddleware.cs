using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Deed.Api.Middlewares;

internal sealed class SessionRejectionMiddleware(
    RequestDelegate next,
    ILogger<SessionRejectionMiddleware> logger)
{
    internal const string ExpiredHeader = "X-Session-Expired";

    public async Task Invoke(HttpContext context)
    {
        var result = await context.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);

        if (result.Failure is not null)
        {
            logger.LogWarning(
                "Session cookie rejected on {Method} {Path}: {Reason}",
                context.Request.Method,
                context.Request.Path.Value,
                result.Failure.Message);

            context.Response.Headers[ExpiredHeader] = "true";

            await context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        await next(context);
    }
}
