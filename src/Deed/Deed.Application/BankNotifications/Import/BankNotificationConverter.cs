using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.BankRules;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankNotificationConverter(
    IUser user,
    IBankNotificationRepository notificationRepository,
    IBankConnectionRepository connectionRepository,
    ICategoryRepository categoryRepository,
    BankRuleManager rules,
    IUnitOfWork unitOfWork)
{
    internal async Task<Result<BankNotificationContext>> LoadAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var notification = await notificationRepository
            .GetAsync(new BankNotificationsByUserSpecification(user.Id, ids: [id], tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (notification is null)
        {
            return Result.Failure<BankNotificationContext>(DomainErrors.General.NotFound(nameof(notification)));
        }

        if (notification.BankConnectionId is not { } connectionId)
        {
            return Result.Failure<BankNotificationContext>(DomainErrors.Bank.CapitalNotLinked);
        }

        var connection = await connectionRepository
            .GetAsync(new BankConnectionByIdSpecification(connectionId, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (connection is null || connection.IsExcluded)
        {
            return Result.Failure<BankNotificationContext>(DomainErrors.Bank.NotConnected);
        }

        return Result.Success(new BankNotificationContext(notification, connection));
    }

    internal async Task<Result> CheckCategoryAsync(
        int categoryId,
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        var category = await categoryRepository
            .GetAsync(new CategoryByIdSpecification(categoryId), cancellationToken)
            .ConfigureAwait(false);

        if (category is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(category)));
        }

        return category.Type == notification.Direction.ToCategoryType()
            ? Result.Success()
            : Result.Failure(DomainErrors.Bank.CategoryTypeMismatch);
    }

    internal static Result<string?> ResolveRuleText(
        BankNotification notification,
        bool rememberRule,
        string? ruleText)
    {
        if (!rememberRule)
        {
            return Result.Success<string?>(null);
        }

        var counterparty = ruleText?.Trim() ?? BankRuleManager.NameOf(notification);

        if (counterparty is null)
        {
            return Result.Failure<string?>(DomainErrors.Bank.RuleNeedsCounterparty);
        }

        return ruleText is not null && !BankRuleManager.IsUsableText(notification, counterparty)
            ? Result.Failure<string?>(DomainErrors.Bank.RuleTextNotInTransaction)
            : Result.Success<string?>(counterparty);
    }

    internal async Task<Result<int>> FinishAsync(
        BankNotificationContext context,
        Result applied,
        string? ruleText,
        bool convertPast,
        BankRuleTarget target,
        Func<BankConnection, BankNotification, Task<Result>> applyToOthers,
        CancellationToken cancellationToken)
    {
        if (!applied.IsSuccess)
        {
            return Result.Failure<int>(applied.Errors);
        }

        var notification = context.Notification;

        notification.IsRead = true;

        var changed = 1;

        if (ruleText is not null)
        {
            await rules
                .SaveAsync(ruleText, notification.Direction, target.Action, target.CapitalId, target.CategoryId, cancellationToken)
                .ConfigureAwait(false);

            if (convertPast)
            {
                changed += await rules
                    .ConvertPastAsync(
                        notification,
                        ruleText,
                        async (other, candidate) => (await applyToOthers(other, candidate).ConfigureAwait(false)).IsSuccess,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Bank transaction {ExternalId} of {User} converted as {Action}, {Count} changed in total",
            notification.ExternalId,
            user.Id,
            target.Action,
            changed);

        return Result.Success(changed);
    }
}
