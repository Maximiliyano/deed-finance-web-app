using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankNotifications.Commands.ImportAsTransfer;

public sealed record ImportBankNotificationAsTransferCommand(
    int Id,
    int CapitalId,
    decimal? Amount,
    bool RememberRule,
    bool ConvertPast) : ICommand<int>;
