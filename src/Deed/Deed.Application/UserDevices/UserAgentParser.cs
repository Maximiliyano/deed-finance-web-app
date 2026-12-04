namespace Deed.Application.UserDevices;

public static class UserAgentParser
{
    public const string UnknownDevice = "Unknown device";

    private const string UnknownBrowser = "Unknown browser";

    private static readonly (string Token, string Name)[] Browsers =
    [
        ("Edg/", "Edge"),
        ("EdgA/", "Edge"),
        ("EdgiOS/", "Edge"),
        ("Edge/", "Edge"),
        ("OPR/", "Opera"),
        ("OPT/", "Opera"),
        ("Opera", "Opera"),
        ("SamsungBrowser/", "Samsung Internet"),
        ("Firefox/", "Firefox"),
        ("FxiOS/", "Firefox"),
        ("Chrome/", "Chrome"),
        ("CriOS/", "Chrome"),
        ("Chromium/", "Chromium")
    ];

    public static string Describe(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return UnknownDevice;
        }

        var browser = DetectBrowser(userAgent);
        var system = DetectSystem(userAgent);

        if (browser is null && system is null)
        {
            return UnknownDevice;
        }

        return $"{browser ?? UnknownBrowser}{(system is null ? string.Empty : " on " + system)}";
    }

    private static string? DetectBrowser(string userAgent)
    {
        foreach (var (token, name) in Browsers)
        {
            var index = userAgent.IndexOf(token, StringComparison.Ordinal);

            if (index >= 0)
            {
                return WithVersion(name, userAgent, index + token.Length);
            }
        }

        const string safariVersionToken = "Version/";
        var versionIndex = userAgent.IndexOf(safariVersionToken, StringComparison.Ordinal);

        return versionIndex >= 0 && userAgent.Contains("Safari/", StringComparison.Ordinal)
            ? WithVersion("Safari", userAgent, versionIndex + safariVersionToken.Length)
            : null;
    }

    private static string WithVersion(
        string name,
        string userAgent,
        int start)
    {
        var end = start;

        while (end < userAgent.Length && char.IsAsciiDigit(userAgent[end]))
        {
            end++;
        }

        return end > start ? $"{name} {userAgent[start..end]}" : name;
    }

    private static string? DetectSystem(string userAgent)
    {
        if (Has(userAgent, "iPhone") || Has(userAgent, "iPad") || Has(userAgent, "iPod"))
        {
            return "iOS";
        }

        if (Has(userAgent, "Android"))
        {
            return "Android";
        }

        if (Has(userAgent, "Windows"))
        {
            return "Windows";
        }

        if (Has(userAgent, "Macintosh") || Has(userAgent, "Mac OS X"))
        {
            return "macOS";
        }

        if (Has(userAgent, "CrOS"))
        {
            return "ChromeOS";
        }

        return Has(userAgent, "Linux") || Has(userAgent, "X11") ? "Linux" : null;
    }

    private static bool Has(
        string userAgent,
        string token) =>
        userAgent.Contains(token, StringComparison.Ordinal);
}
