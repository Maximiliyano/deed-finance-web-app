using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankRules.Responses;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankRules.Queries.GetAll;

internal sealed class GetBankRulesQueryHandler(
    IUser user,
    IBankRuleRepository repository)
    : IQueryHandler<GetBankRulesQuery, IReadOnlyList<BankRuleResponse>>
{
    public async Task<Result<IReadOnlyList<BankRuleResponse>>> Handle(
        GetBankRulesQuery query,
        CancellationToken cancellationToken)
    {
        var rules = await repository.GetByUserAsync(user.Id, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<BankRuleResponse> response =
            [.. rules.Select(r => new BankRuleResponse(r.Id, r.Counterparty, r.Direction.ToString(), r.Action.ToString(), r.CapitalId, r.CategoryId))];

        return Result.Success(response);
    }
}
