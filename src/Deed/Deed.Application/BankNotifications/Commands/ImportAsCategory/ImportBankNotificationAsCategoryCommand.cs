using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankNotifications.Commands.ImportAsCategory;

public sealed record ImportBankNotificationAsCategoryCommand(
    int Id,
    int CategoryId,
    bool RememberRule,
    bool ConvertPast,
    string? RuleText = null) : ICommand<int>;
