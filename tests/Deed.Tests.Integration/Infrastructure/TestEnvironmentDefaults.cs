namespace Deed.Tests.Integration.Infrastructure;

internal static class TestEnvironmentDefaults
{
    public static void Apply()
    {
        SetIfMissing("AuthSettings__ClientId", "test-client-id");
        SetIfMissing("AuthSettings__Domain", "https://test.auth0.com");
        SetIfMissing("AuthSettings__ClientSecret", "test-client-secret");
        SetIfMissing("AuthSettings__Audience", "https://test-api");
    }

    private static void SetIfMissing(
        string name,
        string value)
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
        {
            Environment.SetEnvironmentVariable(name, value);
        }
    }
}
