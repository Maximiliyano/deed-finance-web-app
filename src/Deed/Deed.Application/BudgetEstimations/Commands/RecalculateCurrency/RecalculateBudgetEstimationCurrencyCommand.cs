using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BudgetEstimations.Commands.RecalculateCurrency;

public sealed record RecalculateBudgetEstimationCurrencyCommand(
    int CapitalId)
    : ICommand<int>;
