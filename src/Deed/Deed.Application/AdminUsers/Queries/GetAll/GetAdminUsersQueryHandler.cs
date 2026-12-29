using Deed.Application.Abstractions.Messaging;
using Deed.Application.AdminUsers.Responses;
using Deed.Application.Auth;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.AdminUsers.Queries.GetAll;

internal sealed class GetAdminUsersQueryHandler(
    IUserDirectoryRepository repository,
    IUser user)
    : IQueryHandler<GetAdminUsersQuery, AdminUsersPageResponse>
{
    public async Task<Result<AdminUsersPageResponse>> Handle(
        GetAdminUsersQuery query,
        CancellationToken cancellationToken)
    {
        var page = await repository
            .GetPageAsync(
                query.Search,
                user.ActorId,
                (query.Page - 1) * query.PageSize,
                query.PageSize,
                cancellationToken)
            .ConfigureAwait(false);

        var counts = await repository
            .GetDataCountsAsync([.. page.Items.Select(u => u.UserId)], cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AdminUserResponse> items =
        [
            .. page.Items.Select(u => new AdminUserResponse(
                u.UserId,
                u.Email,
                ToResponse(counts.GetValueOrDefault(u.UserId, UserDataCounts.Empty))))
        ];

        return Result.Success(new AdminUsersPageResponse(page.Total, query.Page, query.PageSize, items));
    }

    private static AdminUserCountsResponse ToResponse(UserDataCounts counts)
        => new(
            counts.Capitals,
            counts.Expenses,
            counts.Incomes,
            counts.Transfers,
            counts.Goals,
            counts.Debts,
            counts.UtilityBills,
            counts.BankConnections);
}
