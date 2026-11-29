using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace Deed.Api.Extensions;

internal static class DeviceCookie
{
    internal const string Name = "deed_device";

    private const int IdBytes = 32;
    private const int MaxLength = 128;
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(365);

    internal static string? Read(HttpContext context)
    {
        var value = context.Request.Cookies[Name];

        return string.IsNullOrWhiteSpace(value) || value.Length > MaxLength ? null : value;
    }

    internal static string ReadOrIssue(HttpContext context)
    {
        var id = Read(context) ?? WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(IdBytes));

        context.Response.Cookies.Append(Name, id, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            MaxAge = Lifetime,
            IsEssential = true,
            Path = "/"
        });

        return id;
    }
}
