using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.TransferRequests.Responses;
using Deed.Application.TransferRequests.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.TransferRequests.Queries.GetAll;

internal sealed class GetTransferRequestsQueryHandler(
    IUser user,
    ITransferRequestRepository repository)
    : IQueryHandler<GetTransferRequestsQuery, TransferRequestsResponse>
{
    public async Task<Result<TransferRequestsResponse>> Handle(
        GetTransferRequestsQuery query,
        CancellationToken cancellationToken)
    {
        var incoming = await repository
            .GetAllAsync(new PendingTransferRequestsSpecification(user.Id, incoming: true), cancellationToken)
            .ConfigureAwait(false);

        var outgoing = await repository
            .GetAllAsync(new PendingTransferRequestsSpecification(user.Id, incoming: false), cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(new TransferRequestsResponse(
            [.. incoming.Select(r => ToResponse(r, r.SenderLabel, includeSource: false))],
            [.. outgoing.Select(r => ToResponse(r, r.RecipientLabel, includeSource: true))]));
    }

    private static TransferRequestResponse ToResponse(
        TransferRequest request,
        string? counterparty,
        bool includeSource)
        => new(
            request.Id,
            counterparty,
            request.Amount,
            request.Currency.ToString(),
            request.Note,
            includeSource ? request.SourceCapitalId : null,
            request.CreatedAt);
}
