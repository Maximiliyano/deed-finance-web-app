using Deed.Application.Abstractions.Settings;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankTransactionImporter(
    ICapitalRepository capitalRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    IBankCategorySuggester suggester,
    ITransferRepository transferRepository,
    IOwnTransferMatcher ownTransferMatcher,
    IDateTimeProvider dateTimeProvider,
    IOptions<OwnTransferSettings> ownTransferOptions)
    : IBankTransactionImporter
{
    private const int MaxPurposeLength = 255;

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

        if (capital.IsManaged)
        {
            var lookup = await ownTransferMatcher.FindAsync(capital, notification, cancellationToken).ConfigureAwait(false);

            if (lookup.Match is { } match)
            {
                return CreateTransfer(capital, notification, match);
            }

            if (lookup.CounterpartMayArrive && IsHeld(notification))
            {
                return Result.Failure(DomainErrors.Bank.AwaitingCounterpart);
            }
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

        return Result.Success();
    }

    private Result CreateTransfer(Capital capital, BankNotification notification, OwnTransferMatch match)
    {
        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;
        var source = outgoing ? capital : match.CounterpartCapital;
        var destination = outgoing ? match.CounterpartCapital : capital;
        var sent = outgoing ? notification : match.Counterpart;
        var received = outgoing ? match.Counterpart : notification;

        source.Balance -= sent.Amount;
        destination.Balance += received.Amount;

        transferRepository.Create(new Transfer
        {
            Amount = sent.Amount,
            DestinationAmount = received.Amount,
            SourceCapitalId = source.Id,
            DestinationCapitalId = destination.Id,
            CreatedBy = notification.CreatedBy
        });

        notification.ImportStatus = BankImportStatus.Imported;
        match.Counterpart.ImportStatus = BankImportStatus.Imported;

        return Result.Success();
    }

    private bool IsHeld(BankNotification notification)
    {
        var now = dateTimeProvider.UtcNow;
        var firstSeen = notification.CreatedAt == default ? now : notification.CreatedAt;

        return now - firstSeen < TimeSpan.FromMinutes(Math.Max(ownTransferOptions.Value.HoldMinutes, 0));
    }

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
