using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Incomes.Commands.ConvertToTransfer;

public sealed record ConvertIncomeToTransferCommand(
    int Id,
    int CapitalId,
    decimal? OtherAmount,
    bool KeepBalances)
    : ICommand<int>;
