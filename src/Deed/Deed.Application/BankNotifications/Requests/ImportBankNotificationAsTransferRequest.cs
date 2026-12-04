namespace Deed.Application.BankNotifications.Requests;

public sealed record ImportBankNotificationAsTransferRequest(
    int CapitalId,
    decimal? Amount = null,
    bool RememberRule = false,
    bool ConvertPast = false);
