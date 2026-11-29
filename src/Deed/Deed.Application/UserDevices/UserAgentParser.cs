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
            if (userAgent.Contains(token, StringComparison.Ordinal))
            {
                return name;
            }
        }

        return userAgent.Contains("Safari/", StringComparison.Ordinal) && userAgent.Contains("Version/", StringComparison.Ordinal)
            ? "Safari"
            : null;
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

    private static bool Has(string userAgent, string token) =>
        userAgent.Contains(token, StringComparison.Ordinal);
}
