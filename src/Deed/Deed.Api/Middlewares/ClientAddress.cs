using Deed.Application.Abstractions.Settings;
using Microsoft.Extensions.Options;

namespace Deed.Api.Middlewares;

internal static class ClientAddress
{
    internal static string Resolve(HttpContext context)
    {
        string? key = context.RequestServices.GetRequiredService<IOptions<ProxySettings>>().Value.Key;

        if (!string.IsNullOrEmpty(key) && ProxyKeyMiddleware.CarriesKey(context, key))
        {
            string forwarded = context.Request.Headers[ProxyHeaders.ClientIp].ToString();

            if (forwarded.Length > 0)
            {
                return forwarded;
            }
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
