
namespace Deed.Application.Reminders;

internal sealed record DigestActivity(
    DateTimeOffset Since,
    decimal Expenses,
    decimal Incomes,
    IReadOnlyList<DigestCategory> TopExpenses);
