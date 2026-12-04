using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankRules.Responses;

namespace Deed.Application.BankRules.Queries.GetAll;

public sealed record GetBankRulesQuery : IQuery<IReadOnlyList<BankRuleResponse>>;
