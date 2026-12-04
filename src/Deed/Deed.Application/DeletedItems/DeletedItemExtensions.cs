using Deed.Application.DeletedItems.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.DeletedItems;

internal static class DeletedItemExtensions
{
    private const string In = "In";
    private const string Out = "Out";

    public static DeletedItemResponse ToDeletedItem(
        this Capital capital,
        int retentionMonths)
        => Create(DeletedItemKind.Capital, capital, retentionMonths, capital.Name, null, capital.Balance, capital.Currency.ToString(), null, null);

    public static DeletedItemResponse ToDeletedItem(
        this Expense expense,
        int retentionMonths)
        => Create(
            DeletedItemKind.Expense,
            expense,
            retentionMonths,
            string.IsNullOrWhiteSpace(expense.Purpose) ? expense.Category.Name : expense.Purpose,
            Join(expense.Category.Name, expense.Capital?.Name),
            expense.Amount,
            expense.Capital?.Currency.ToString(),
            Out,
            DeletedItemRules.BlockedBy(expense));

    public static DeletedItemResponse ToDeletedItem(
        this Income income,
        int retentionMonths)
        => Create(
            DeletedItemKind.Income,
            income,
            retentionMonths,
            string.IsNullOrWhiteSpace(income.Purpose) ? income.Category?.Name ?? "Income" : income.Purpose,
            Join(income.Category?.Name, income.Capital?.Name),
            income.Amount,
            income.Capital?.Currency.ToString(),
            In,
            DeletedItemRules.BlockedBy(income));

    public static DeletedItemResponse ToDeletedItem(
        this Transfer transfer,
        int retentionMonths)
        => Create(
            DeletedItemKind.Transfer,
            transfer,
            retentionMonths,
            $"{transfer.SourceCapital?.Name} → {transfer.DestinationCapital?.Name}",
            null,
            transfer.Amount,
            transfer.SourceCapital?.Currency.ToString(),
            null,
            DeletedItemRules.BlockedBy(transfer));

    public static DeletedItemResponse ToDeletedItem(
        this Goal goal,
        int retentionMonths)
        => Create(DeletedItemKind.Goal, goal, retentionMonths, goal.Title, goal.Note, goal.TargetAmount, goal.Currency.ToString(), null, null);

    public static DeletedItemResponse ToDeletedItem(
        this Debt debt,
        int retentionMonths)
        => Create(
            DeletedItemKind.Debt,
            debt,
            retentionMonths,
            debt.Item,
            $"{debt.Source} → {debt.Recipient}",
            debt.Amount,
            debt.Currency.ToString(),
            null,
            null);

    public static DeletedItemResponse ToDeletedItem(
        this BudgetEstimation estimation,
        int retentionMonths)
        => Create(
            DeletedItemKind.BudgetEstimation,
            estimation,
            retentionMonths,
            estimation.Description,
            null,
            estimation.BudgetAmount,
            estimation.BudgetCurrency.ToString(),
            null,
            null);

    public static DeletedItemResponse ToDeletedItem(
        this UtilityBill bill,
        int retentionMonths)
        => Create(
            DeletedItemKind.UtilityBill,
            bill,
            retentionMonths,
            bill.Name,
            Join(bill.Category?.Name, bill.Capital?.Name),
            bill.EstimatedAmount,
            bill.Currency.ToString(),
            null,
            DeletedItemRules.BlockedBy(bill));

    private static DeletedItemResponse Create<TEntity>(
        DeletedItemKind kind,
        TEntity entity,
        int retentionMonths,
        string title,
        string? details,
        decimal amount,
        string? currency,
        string? direction,
        Error? blocked)
        where TEntity : Entity, ISoftDeletableEntity
    {
        var deletedAt = entity.DeletedAt ?? DateTimeOffset.UtcNow;

        return new DeletedItemResponse(
            kind.ToString(),
            entity.Id,
            title,
            string.IsNullOrWhiteSpace(details) ? null : details,
            amount,
            currency,
            direction,
            deletedAt,
            deletedAt.AddMonths(retentionMonths),
            blocked?.Message);
    }

    private static string? Join(
        string? first,
        string? second)
        => string.Join(" · ", new[] { first, second }.Where(part => !string.IsNullOrWhiteSpace(part)));
}
