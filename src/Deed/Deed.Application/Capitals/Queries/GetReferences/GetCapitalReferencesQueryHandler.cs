using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Responses;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Capitals.Queries.GetReferences;

internal sealed class GetCapitalReferencesQueryHandler(
    ICapitalRepository repository,
    IUser user)
    : IQueryHandler<GetCapitalReferencesQuery, CapitalReferencesResponse>
{
    public async Task<Result<CapitalReferencesResponse>> Handle(
        GetCapitalReferencesQuery query,
        CancellationToken cancellationToken)
    {
        if (!await repository.AnyAsync(new CapitalByIdSpecification(query.Id, user.Id), cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<CapitalReferencesResponse>(DomainErrors.General.NotFound("capital"));
        }

        var counts = await repository.GetReferenceCountsAsync(query.Id, cancellationToken).ConfigureAwait(false);

        return Result.Success(new CapitalReferencesResponse(
            counts.Expenses,
            counts.Incomes,
            counts.Transfers,
            counts.UtilityBills,
            counts.Debts,
            counts.BudgetEstimations,
            counts.BankConnections));
    }
}
