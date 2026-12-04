using System.Text;
using Deed.Application.Auth.Picture;

namespace Deed.Tests.Integration.Infrastructure;

internal sealed class FakeProfilePictureService : IProfilePictureService
{
    public Task<ProfilePicture?> GetAsync(
        Uri source,
        CancellationToken cancellationToken) =>
        Task.FromResult<ProfilePicture?>(new ProfilePicture(Encoding.UTF8.GetBytes(source.AbsoluteUri), "image/png"));
}
