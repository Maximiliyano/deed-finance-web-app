namespace Deed.Application.Auth;

public static class AuthConstants
{
    public const string AuthenticationScheme = "Auth0";

    public const string ResponseType = "code";

    public const string ExplicitLoginKey = "explicit_login";

    public const string AdminOnlyPolicy = "AdminOnly";

    public const string ActingAsHeader = "X-Act-As";

    public const string ActingAsItemKey = "deed.acting-as";

    public const string DefaultUserName = "System";

    public const int SessionHours = 8;

    public const int EntityLimit = 3;

    public const int SeededCapitalMaxId = 4;
}
