using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Expenses.Commands.ConvertToTransfer;

public sealed record ConvertExpenseToTransferCommand(
    int Id,
    int CapitalId,
    decimal? OtherAmount,
    bool KeepBalances)
    : ICommand<int>;
