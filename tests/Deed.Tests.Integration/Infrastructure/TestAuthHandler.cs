using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Integration.Infrastructure;

internal sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string UserHeader = "X-Test-User";
    internal const string EmailHeader = "X-Test-Email";
    internal const string RoleHeader = "X-Test-Role";
    internal const string PictureHeader = "X-Test-Picture";

    private const string DefaultEmail = "test@deed.finance";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string user = Request.Headers[UserHeader].FirstOrDefault() ?? DeedApiFactory.TestUser;
        string email = Request.Headers[EmailHeader].FirstOrDefault() ?? DefaultEmail;

        List<Claim> claims =
        [
            new("name", user),
            new("sub", user),
            new(ClaimTypes.NameIdentifier, user),
            new("email", email),
            new(ClaimTypes.Email, email),
            new("email_verified", "true")
        ];

        string? picture = Request.Headers[PictureHeader].FirstOrDefault();

        if (!string.IsNullOrEmpty(picture))
        {
            claims.Add(new Claim("picture", picture));
        }

        string? role = Request.Headers[RoleHeader].FirstOrDefault();

        if (!string.IsNullOrEmpty(role))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        ClaimsIdentity identity = new(claims, "Test");
        ClaimsPrincipal principal = new(identity);
        AuthenticationTicket ticket = new(principal, "Test");

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
