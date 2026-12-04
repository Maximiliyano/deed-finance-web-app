using Deed.Application.Abstractions.Messaging;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankContacts.Reapply;
using Deed.Application.BankContacts.Responses;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Debts.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankContacts.Commands.Reapply;

internal sealed class ReapplyBankContactsCommandHandler(
    IUser user,
    IBankContactRepository contactRepository,
    IBankConnectionRepository connectionRepository,
    IBankNotificationRepository notificationRepository,
    IDebtRepository debtRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    IBankCategorySuggester suggester,
    BankContactReapplyExecutor executor,
    IOptions<BankPairingSettings> settings)
    : ICommandHandler<ReapplyBankContactsCommand, BankContactReapplyResponse>
{
    private const int MaxRows = 5000;

    public async Task<Result<BankContactReapplyResponse>> Handle(
        ReapplyBankContactsCommand command,
        CancellationToken cancellationToken)
    {
        var contacts = await contactRepository.GetByUserAsync(user.Id, cancellationToken).ConfigureAwait(false);

        if (contacts.Count == 0)
        {
            return Result.Success(new BankContactReapplyResponse(command.DryRun, 0, 0, 0, new BankContactReapplySkippedResponse(0, 0, 0, 0), []));
        }

        var connections = (await connectionRepository
            .GetAllAsync(new BankConnectionByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(c => c.Id);

        var notifications = (await notificationRepository
            .GetAllAsync(new BankNotificationsByUserSpecification(user.Id, take: MaxRows, kind: BankNotificationKind.Transaction, tracking: true), cancellationToken)
            .ConfigureAwait(false))
            .ToList();

        var debts = (await debtRepository
            .GetAllAsync(new OpenBankDebtsSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToList();

        var categories = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (var (key, value) in await expenseRepository.GetLiveBankRecordCategoriesAsync(user.Id, cancellationToken).ConfigureAwait(false))
        {
            categories[key] = value;
        }

        foreach (var (key, value) in await incomeRepository.GetLiveBankRecordCategoriesAsync(user.Id, cancellationToken).ConfigureAwait(false))
        {
            categories[key] = value;
        }

        var input = new BankReapplyInput(
            notifications,
            connections,
            contacts,
            debts,
            categories,
            await GiftCategoryAsync(BankTransactionDirection.Outgoing, cancellationToken).ConfigureAwait(false),
            await GiftCategoryAsync(BankTransactionDirection.Incoming, cancellationToken).ConfigureAwait(false),
            settings.Value);

        var plan = BankContactReapplyPlanner.Plan(input);
        var items = new List<BankContactReapplyItemResponse>(plan.Count);

        foreach (var action in plan)
        {
            if (command.DryRun || action.Kind == BankReapplyKind.NeedsYou)
            {
                items.Add(ToItem(action, action.Kind == BankReapplyKind.NeedsYou ? "NeedsYou" : "Planned", action.Reason));

                continue;
            }

            var outcome = await executor.ApplyAsync(action, connections, cancellationToken).ConfigureAwait(false);

            items.Add(ToItem(action, outcome.Applied ? "Applied" : "Skipped", outcome.Reason));
        }

        var response = new BankContactReapplyResponse(
            command.DryRun,
            items.Count(i => i.Outcome is "Planned" or "Applied" or "Skipped"),
            items.Count(i => i.Outcome == "Applied"),
            items.Count(i => i.Outcome == "NeedsYou"),
            BankContactReapplyPlanner.Summarize(input, plan),
            items);

        Log.Information(
            "Bank contacts re-applied for {User} (dry run {DryRun}): planned {Planned}, applied {Applied}, need you {NeedsYou}",
            user.Id,
            command.DryRun,
            response.Planned,
            response.Applied,
            response.NeedsYou);

        return Result.Success(response);
    }

    private async Task<int?> GiftCategoryAsync(
        BankTransactionDirection direction,
        CancellationToken cancellationToken)
    {
        var categories = await suggester.CategoriesAsync(direction, cancellationToken).ConfigureAwait(false);

        return BankCategoryResolver.ResolveConcept(direction, categories, BankCategoryConcept.Gifts)?.Id;
    }

    private static BankContactReapplyItemResponse ToItem(
        BankReapplyAction action,
        string outcome,
        string? reason)
    {
        var notification = action.Notification;
        var other = action.Other;

        var title = action.Kind == BankReapplyKind.OwnTransfer
            ? "Between your own accounts"
            : action.Match?.Contact.Name ?? notification.Counterparty ?? "Unknown";

        var detail = action.Kind switch
        {
            BankReapplyKind.OwnTransfer => $"{notification.AccountLabel} -> {other?.AccountLabel}",
            BankReapplyKind.LinkDebt => $"Links the debt to {action.Match?.Contact.Name}",
            BankReapplyKind.Repayment => $"Closes the debt of {action.Debt?.Amount:N2} {action.Debt?.Currency}",
            BankReapplyKind.Debt => notification.Direction == BankTransactionDirection.Outgoing ? "Recorded as money you lent" : "Recorded as money you borrowed",
            BankReapplyKind.Gift => "Moved to the Gifts category",
            _ => notification.Purpose
        };

        return new BankContactReapplyItemResponse(
            action.Kind.ToString(),
            outcome,
            notification.Id,
            other?.Id,
            title,
            detail,
            notification.Amount,
            notification.Currency,
            notification.OccurredAt,
            reason);
    }
}
