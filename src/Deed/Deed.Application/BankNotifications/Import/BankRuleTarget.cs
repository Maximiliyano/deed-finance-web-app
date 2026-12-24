using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

internal sealed record BankRuleTarget(
    BankRuleAction Action,
    int? CapitalId = null,
    int? CategoryId = null);
