using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Ai;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Responses;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Queries.GetAll;

internal sealed class GetBankNotificationsQueryHandler(
    IUser user,
    IBankNotificationRepository repository,
    IBankConnectionRepository connectionRepository,
    IBankCategorySuggester suggester,
    IAiCategorySuggestion aiSuggestion)
    : IQueryHandler<GetBankNotificationsQuery, BankNotificationsResponse>
{
    private const int MaxLimit = 100;

    public async Task<Result<BankNotificationsResponse>> Handle(
        GetBankNotificationsQuery query,
        CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(query.Limit, 1, MaxLimit);

        var connections = await connectionRepository
            .GetAllAsync(new BankConnectionByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false);

        var (connectionIds, _) = BankConnectionScope.Resolve(connections, null, null);

        var items = await repository
            .GetAllAsync(new BankNotificationsByUserSpecification(user.Id, query.UnreadOnly, take: limit, connectionIds: connectionIds), cancellationToken)
            .ConfigureAwait(false);

        var unread = await repository
            .CountAsync(new BankNotificationsByUserSpecification(user.Id, unreadOnly: true, connectionIds: connectionIds), cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(new BankNotificationsResponse(unread, await items.ToResponsesAsync(suggester, aiSuggestion, cancellationToken).ConfigureAwait(false)));
    }
}
