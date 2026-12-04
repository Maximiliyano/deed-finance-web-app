using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankNotifications.Commands.ImportAsDebt;

public sealed record ImportBankNotificationAsDebtCommand(
    int Id,
    bool RememberRule,
    bool ConvertPast) : ICommand<int>;
