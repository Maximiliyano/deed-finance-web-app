using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.Auth;

internal static class AnonymousLimitExtensions
{
    internal static async Task<Error?> CheckAnonymousLimitAsync(
        this IUser user,
        Func<Task<int>> countAsync)
    {
        if (user.IsAuthenticated)
        {
            return null;
        }

        var count = await countAsync().ConfigureAwait(false);

        return count >= AuthConstants.EntityLimit ? DomainErrors.Anonymous.LimitReached : null;
    }
}
