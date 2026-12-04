namespace Deed.Application.BankNotifications.Requests;

public sealed record ImportBankNotificationAsDebtRequest(
    bool RememberRule = false,
    bool ConvertPast = false);
