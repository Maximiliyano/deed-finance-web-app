using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankNotifications;
using Deed.Application.Incomes.Responses;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Incomes.Queries.GetAll;

internal sealed class GetIncomesQueryHandler(
    IUser user,
    IIncomeRepository incomeRepository,
    BankRowInfoLoader bankRows) : IQueryHandler<GetIncomesQuery, IEnumerable<IncomeResponse>>
{
    public async Task<Result<IEnumerable<IncomeResponse>>> Handle(
        GetIncomesQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(user.Id);

        var stored = await incomeRepository.GetAllAsync(new IncomesByQuerySpecification(user.Id, query.PeriodStart?.ToUtcOffset(), query.PeriodEnd?.ToUtcOffset()), cancellationToken).ConfigureAwait(false);
        var bank = await bankRows.LoadAsync(stored.Select(i => i.BankExternalId), cancellationToken).ConfigureAwait(false);

        return Result.Success(stored.ToResponses(bank));
    }
}
