using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.TransferRequests;
using Deed.Application.Users.Responses;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Users.Queries.Search;

internal sealed class SearchUsersQueryHandler(
    IUser user,
    IUserDirectoryRepository directory)
    : IQueryHandler<SearchUsersQuery, IReadOnlyList<UserSearchResponse>>
{
    internal const int MaxResults = 10;

    public async Task<Result<IReadOnlyList<UserSearchResponse>>> Handle(
        SearchUsersQuery query,
        CancellationToken cancellationToken)
    {
        var entries = await directory
            .SearchByEmailAsync(query.Term.Trim(), user.Id, MaxResults, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<UserSearchResponse> response =
            [.. entries.Select(e => new UserSearchResponse(e.UserId, EmailMasker.Mask(e.Email) ?? e.UserId))];

        return Result.Success(response);
    }
}
