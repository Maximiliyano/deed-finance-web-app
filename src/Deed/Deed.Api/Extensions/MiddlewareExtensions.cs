using Deed.Api.Middlewares;

namespace Deed.Api.Extensions;

internal static class MiddlewareExtensions
{
    internal static IApplicationBuilder UseProxyKey(this IApplicationBuilder app)
        => app.UseMiddleware<ProxyKeyMiddleware>();

    internal static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        => app.UseMiddleware<SecurityHeadersMiddleware>();

    internal static IApplicationBuilder UseSessionRejection(this IApplicationBuilder app)
        => app.UseMiddleware<SessionRejectionMiddleware>();

    internal static IApplicationBuilder UseActingAs(this IApplicationBuilder app)
        => app.UseMiddleware<ActingAsMiddleware>();

    internal static IApplicationBuilder UseRequestContextLogging(this IApplicationBuilder app)
        => app.UseMiddleware<RequestContextLoggingMiddleware>();
}
