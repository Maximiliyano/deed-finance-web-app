using Deed.Domain.Entities;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;

namespace Deed.DataMigrator;

internal static class CopyPlan
{
    public static IReadOnlyList<ITableCopier> Tables { get; } =
    [
        ForEntity<Category>(),
        ForEntity<Exchange>(),
        ForEntity<Tag>(),
        ForEntity<UserSettings>(),
        ForEntity<Capital>(),
        ForEntity<BankConnection>(),
        ForEntity<BankAccount>(),
        ForEntity<BankContact>(),
        ForEntity<BankContactIdentifier>(),
        ForEntity<BankRule>(),
        ForEntity<BankNotification>(),
        ForEntity<Goal>(),
        ForEntity<BudgetEstimation>(),
        ForEntity<Debt>(),
        ForEntity<UtilityBill>(),
        ForEntity<Expense>(),
        ForEntity<Income>(),
        ForEntity<Transfer>(),
        ForEntity<ExpenseTag>(),
        ForEntity<IncomeTag>(),
        ForEntity<TransferRequest>(),
        new TableCopier<DataProtectionKey>(key => key.Id)
    ];

    public static IReadOnlyList<ISumCheck> Sums { get; } =
    [
        new SumCheck<Capital>("Capital.Balance", c => c.Balance),
        new SumCheck<Expense>("Expense.Amount", e => e.Amount),
        new SumCheck<Income>("Income.Amount", i => i.Amount),
        new SumCheck<Transfer>("Transfer.Amount", t => t.Amount),
        new SumCheck<Transfer>("Transfer.DestinationAmount", t => t.DestinationAmount),
        new SumCheck<Debt>("Debt.Amount", d => d.Amount),
        new SumCheck<Goal>("Goal.CurrentAmount", g => g.CurrentAmount),
        new SumCheck<BankNotification>("BankNotification.Amount", n => n.Amount),
        new SumCheck<BankNotification>("BankNotification.BalanceAfter", n => n.BalanceAfter ?? 0m),
        new SumCheck<UtilityBill>("UtilityBill.EstimatedAmount", b => b.EstimatedAmount),
        new SumCheck<BudgetEstimation>("BudgetEstimation.BudgetAmount", e => e.BudgetAmount),
        new SumCheck<Category>("Category.MonthlyLimit", c => c.MonthlyLimit),
        new SumCheck<Expense>("Expense.MeterReading", e => e.MeterReading ?? 0m)
    ];

    private static TableCopier<T> ForEntity<T>()
        where T : Entity
        => new(entity => entity.Id);
}
