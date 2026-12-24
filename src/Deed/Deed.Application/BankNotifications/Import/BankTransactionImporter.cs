using Deed.Application.BankRules;
using Deed.Application.Categories.Specifications;
using Deed.Application.Debts.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankTransactionImporter(
    ICapitalRepository capitalRepository,
    BankCountedRecords records,
    IBankCategorySuggester suggester,
    IBankTransferImporter transferImporter,
    IBankDebtImporter debtImporter,
    IBankRuleRepository ruleRepository,
    ICategoryRepository categoryRepository,
    IBankAutomation automation,
    IDebtRepository debtRepository)
    : IBankTransactionImporter
{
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

        var capital = await capitalRepository.GetTrackedAsync(capitalId, notification.CreatedBy, cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(capital)));
        }

        if (notification.CapitalConflict(capital) is { } conflict)
        {
            return Result.Failure(conflict);
        }

        if (categoryId is null && !notification.SkipAutomation)
        {
            var decision = await automation.DecideAsync(connection, notification, cancellationToken).ConfigureAwait(false);

            if (decision.Terminal is { } terminal)
            {
                notification.ReviewReason = BankReviewReasons.Of(terminal);

                return terminal;
            }

            notification.ReviewReason = null;
            categoryId = decision.CategoryId;
        }

        var rule = categoryId is null ? await FindRuleAsync(notification, cancellationToken).ConfigureAwait(false) : null;

        if (rule is { Action: BankRuleAction.Category })
        {
            if (rule.CategoryId is { } ruleCategory && await IsUsableCategoryAsync(ruleCategory, notification.Direction, cancellationToken).ConfigureAwait(false))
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

            LogRuleFailure("Transfer", rule, notification, transferred);
        }
        else if (rule is { Action: BankRuleAction.Debt })
        {
            if (await HasOpenOppositeDebtAsync(notification, cancellationToken).ConfigureAwait(false))
            {
                var unclear = Result.Failure(DomainErrors.Bank.RepaymentUnclear);

                notification.ReviewReason = BankReviewReasons.Of(unclear);

                return unclear;
            }

            var recorded = await debtImporter
                .ImportAsync(connection, notification, cancellationToken)
                .ConfigureAwait(false);

            if (recorded.IsSuccess)
            {
                return recorded;
            }

            LogRuleFailure("Debt", rule, notification, recorded);
        }

        var resolvedCategoryId = categoryId ?? await suggester.ResolveAsync(connection, notification, cancellationToken).ConfigureAwait(false);

        if (resolvedCategoryId is null)
        {
            return Result.Failure(DomainErrors.Bank.CategoryRequired);
        }

        records.Create(notification, capital.Id, resolvedCategoryId.Value);
        notification.ApplyTo(capital);
        notification.MarkImported();

        return Result.Success();
    }

    internal static bool Mentions(
        BankNotification notification,
        string text)
        => notification.Counterparty?.Contains(text, StringComparison.OrdinalIgnoreCase) == true
            || notification.Purpose?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

    private async Task<bool> HasOpenOppositeDebtAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        var person = BankCategoryResolver.Normalize(BankRuleManager.NameOf(notification));

        if (person.Trim().Length == 0)
        {
            return false;
        }

        var closes = notification.Direction == BankTransactionDirection.Incoming ? DebtDirection.Lent : DebtDirection.Borrowed;

        var debts = await debtRepository
            .GetAllAsync(new OpenDebtsByUserSpecification(notification.CreatedBy), cancellationToken)
            .ConfigureAwait(false);

        return debts.Any(d => d.Direction == closes
            && string.Equals(d.Currency.ToString(), notification.Currency, StringComparison.OrdinalIgnoreCase)
            && new[] { d.Item, d.Source, d.Recipient }.Any(name => BankCategoryResolver.Normalize(name) == person));
    }

    private static void LogRuleFailure(
        string kind,
        BankRule rule,
        BankNotification notification,
        Result failure)
        => Log.Warning(
            "{Kind} rule '{Counterparty}' could not be applied to {ExternalId} of {User}: {Reason}",
            kind,
            rule.Counterparty,
            notification.ExternalId,
            notification.CreatedBy,
            failure.Errors.FirstOrDefault()?.Code);

    private async Task<bool> IsUsableCategoryAsync(
        int id,
        BankTransactionDirection direction,
        CancellationToken cancellationToken)
    {
        if (!_categoryTypes.TryGetValue(id, out var type))
        {
            type = (await categoryRepository.GetAsync(new CategoryByIdSpecification(id), cancellationToken).ConfigureAwait(false))?.Type;
            _categoryTypes[id] = type;
        }

        return type == direction.ToCategoryType();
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
}
