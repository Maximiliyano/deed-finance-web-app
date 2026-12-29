using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankNotifications.Commands.ImportAsRepayment;

public sealed record ImportBankNotificationAsRepaymentCommand(
    int Id,
    int DebtId) : ICommand;
