namespace Deed.Application.BankNotifications.Requests;

public sealed record ImportBankNotificationAsCategoryRequest(
    int CategoryId,
    bool RememberRule = false,
    bool ConvertPast = false,
    string? RuleText = null);
