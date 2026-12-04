using Serilog;

namespace Deed.Application.Auth.Picture;

internal sealed record CachedPicture(
    string? Base64,
    string? ContentType)
{
    public static CachedPicture Missing { get; } = new(null, null);

    public static CachedPicture From(ProfilePicture picture) =>
        new(Convert.ToBase64String(picture.Data.Span), picture.ContentType);

    public ProfilePicture? ToPicture() =>
        Base64 is null || ContentType is null
            ? null
            : new ProfilePicture(Convert.FromBase64String(Base64), ContentType);
}
