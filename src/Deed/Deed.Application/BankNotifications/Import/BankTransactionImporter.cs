using Deed.Application.Capitals.Specifications;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankTransactionImporter(
    ICapitalRepository capitalRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    IBankCategorySuggester suggester,
    IBankTransferImporter transferImporter,
    IBankDebtImporter debtImporter,
    IBankRuleRepository ruleRepository,
    ICategoryRepository categoryRepository,
    IBankAutomation automation)
    : IBankTransactionImporter
{
    private const int MaxPurposeLength = 255;

    private readonly Dictionary<string, IReadOnlyList<BankRule>> _rules = [];
    private readonly Dictionary<int, CategoryType?> _categoryTypes = [];

    public async Task<Result> ImportAsync(
        BankConnection connection,
        BankNotification notification,
        int? categoryId,
        CancellationToken cancellationToken)
    {
        if (notification.Kind != BankNotificationKind.Transaction
            || notification.Direction == BankTransactionDirection.None
            || notification.ImportStatus == BankImportStatus.Imported)
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        var capital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(capitalId, notification.CreatedBy, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(capital)));
        }

        if (!Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) || currency != capital.Currency)
        {
            return Result.Failure(DomainErrors.Bank.CurrencyMismatch);
        }

        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;

        if (outgoing && capital.OnlyForSavings)
        {
            return Result.Failure(DomainErrors.Capital.ForSavingsOnly);
        }

        if (categoryId is null && !notification.SkipAutomation)
        {
            var decision = await automation.DecideAsync(connection, notification, cancellationToken).ConfigureAwait(false);

            if (decision.Terminal is { } terminal)
            {
                return terminal;
            }

            categoryId = decision.CategoryId;
        }

        var rule = categoryId is null ? await FindRuleAsync(notification, cancellationToken).ConfigureAwait(false) : null;

        if (rule is { Action: BankRuleAction.Category })
        {
            if (rule.CategoryId is { } ruleCategory && await IsUsableCategoryAsync(ruleCategory, outgoing, cancellationToken).ConfigureAwait(false))
            {
                categoryId = ruleCategory;
            }
            else
            {
                Log.Warning(
                    "Category rule '{Counterparty}' of {User} points to a missing or wrong-type category, using the normal category order",
                    rule.Counterparty,
                    notification.CreatedBy);
            }
        }
        else if (rule is { Action: BankRuleAction.OwnAccount, CapitalId: { } ownCapitalId })
        {
            var transferred = await transferImporter
                .ImportAsync(connection, notification, ownCapitalId, null, cancellationToken)
                .ConfigureAwait(false);

            if (transferred.IsSuccess)
            {
                return transferred;
            }

            Log.Warning(
                "Transfer rule '{Counterparty}' could not be applied to {ExternalId} of {User}: {Reason}",
                rule.Counterparty,
                notification.ExternalId,
                notification.CreatedBy,
                transferred.Errors.FirstOrDefault()?.Code);
        }
        else if (rule is { Action: BankRuleAction.Debt })
        {
            var recorded = await debtImporter
                .ImportAsync(connection, notification, cancellationToken)
                .ConfigureAwait(false);

            if (recorded.IsSuccess)
            {
                return recorded;
            }

            Log.Warning(
                "Debt rule '{Counterparty}' could not be applied to {ExternalId} of {User}: {Reason}",
                rule.Counterparty,
                notification.ExternalId,
                notification.CreatedBy,
                recorded.Errors.FirstOrDefault()?.Code);
        }

        var resolvedCategoryId = categoryId
            ?? (await suggester.SuggestAsync(notification, cancellationToken).ConfigureAwait(false))?.Id
            ?? (outgoing ? connection.ExpenseCategoryId : connection.IncomeCategoryId)
            ?? (await suggester.FallbackAsync(notification, cancellationToken).ConfigureAwait(false))?.Id;

        if (resolvedCategoryId is null)
        {
            return Result.Failure(DomainErrors.Bank.CategoryRequired);
        }

        var purpose = BuildPurpose(notification);

        if (outgoing)
        {
            expenseRepository.Create(new Expense
            {
                Amount = notification.Amount,
                PaymentDate = notification.OccurredAt,
                CategoryId = resolvedCategoryId.Value,
                CapitalId = capital.Id,
                Purpose = purpose,
                BankExternalId = notification.ExternalId,
                CreatedBy = notification.CreatedBy
            });

            capital.Balance -= notification.Amount;
        }
        else
        {
            incomeRepository.Create(new Income
            {
                Amount = notification.Amount,
                PaymentDate = notification.OccurredAt,
                CategoryId = resolvedCategoryId.Value,
                CapitalId = capital.Id,
                Purpose = purpose,
                BankExternalId = notification.ExternalId,
                CreatedBy = notification.CreatedBy
            });

            capital.Balance += notification.Amount;
        }

        notification.ImportStatus = BankImportStatus.Imported;
        notification.HeldUntil = null;

        return Result.Success();
    }

    private async Task<bool> IsUsableCategoryAsync(
        int id,
        bool outgoing,
        CancellationToken cancellationToken)
    {
        if (!_categoryTypes.TryGetValue(id, out var type))
        {
            type = (await categoryRepository.GetAsync(new CategoryByIdSpecification(id), cancellationToken).ConfigureAwait(false))?.Type;
            _categoryTypes[id] = type;
        }

        return type == (outgoing ? CategoryType.Expenses : CategoryType.Incomes);
    }

    private async Task<BankRule?> FindRuleAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        if (!_rules.TryGetValue(notification.CreatedBy, out var rules))
        {
            rules = await ruleRepository.GetByUserAsync(notification.CreatedBy, cancellationToken).ConfigureAwait(false);
            _rules[notification.CreatedBy] = rules;
        }

        return rules
            .Where(r => r.Direction == notification.Direction && Mentions(notification, r.Counterparty))
            .OrderByDescending(r => r.Counterparty.Length)
            .FirstOrDefault();
    }

    internal static bool Mentions(
        BankNotification notification,
        string text)
        => notification.Counterparty?.Contains(text, StringComparison.OrdinalIgnoreCase) == true
            || notification.Purpose?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

    internal static string? BuildPurpose(BankNotification notification)
    {
        var parts = new[] { notification.Counterparty, notification.Purpose }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim());

        var text = string.Join(" - ", parts);

        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= MaxPurposeLength ? text : text[..MaxPurposeLength];
    }
}
