using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications;

internal static class BankTransactionDirectionExtensions
{
    internal static CategoryType ToCategoryType(this BankTransactionDirection direction)
        => direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes;
}
