using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankHistoryCapitalImporter(
    ICapitalRepository capitalRepository,
    IBankNotificationRepository notificationRepository,
    IBankConnectionRepository connectionRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    ITransferRepository transferRepository,
    IBankCategorySuggester suggester,
    IUnitOfWork unitOfWork,
    IOptions<OwnTransferSettings> options)
    : IBankHistoryCapitalImporter
{
    private const int BatchSize = 200;

    public async Task<BankHistoryImportResult> ImportAsync(
        BankConnection connection,
        DateTimeOffset? from,
        bool includePending,
        CancellationToken cancellationToken)
    {
        if (connection.CapitalId is not { } capitalId)
        {
            return BankHistoryImportResult.Empty;
        }

        var capital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(capitalId, connection.CreatedBy), cancellationToken)
            .ConfigureAwait(false);

        if (capital is not { IsManaged: true })
        {
            return BankHistoryImportResult.Empty;
        }

        var notifications = (await notificationRepository
            .GetAllAsync(new BankHistoryImportNotificationsSpecification(connection.CreatedBy, connection.Id, from, includePending), cancellationToken)
            .ConfigureAwait(false)).ToList();

        if (notifications.Count == 0)
        {
            return BankHistoryImportResult.Empty;
        }

        var window = TimeSpan.FromMinutes(Math.Max(options.Value.HistoryWindowMinutes, 0));
        var pool = await LoadPoolAsync(connection, capital, notifications, window, cancellationToken).ConfigureAwait(false);

        var counts = new int[3];

        foreach (var batch in notifications.Chunk(BatchSize))
        {
            foreach (var notification in batch)
            {
                var outcome = await ProcessAsync(connection, capital, notification, pool, window, cancellationToken).ConfigureAwait(false);

                counts[(int)outcome]++;
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var result = new BankHistoryImportResult(counts[(int)Outcome.Imported], counts[(int)Outcome.Transferred], counts[(int)Outcome.Skipped]);

        Log.Information(
            "Bank history of {User} ({Label}) added to capital {Capital}: {Imported} imported, {Transfers} own transfers, {Skipped} left staged",
            connection.CreatedBy,
            connection.Label,
            capital.Id,
            result.Imported,
            result.Transfers,
            result.Skipped);

        return result;
    }

    private async Task<Outcome> ProcessAsync(
        BankConnection connection,
        Capital capital,
        BankNotification notification,
        CounterpartPool pool,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) || currency != capital.Currency)
        {
            return Outcome.Skipped;
        }

        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;

        if (outgoing && capital.OnlyForSavings)
        {
            return Outcome.Skipped;
        }

        var counterpart = FindCounterpart(notification, capital, pool, window);

        if (counterpart is not null)
        {
            Pair(notification, capital, counterpart, pool);

            return Outcome.Transferred;
        }

        var categoryId = (await suggester.SuggestAsync(notification, cancellationToken).ConfigureAwait(false))?.Id
            ?? (outgoing ? connection.ExpenseCategoryId : connection.IncomeCategoryId);

        if (categoryId is null)
        {
            return Outcome.Skipped;
        }

        CreateRecord(notification, capital, categoryId.Value);

        notification.ImportStatus = BankImportStatus.Imported;

        return Outcome.Imported;
    }

    private void CreateRecord(BankNotification notification, Capital capital, int categoryId)
    {
        var purpose = BankTransactionImporter.BuildPurpose(notification);

        if (notification.Direction == BankTransactionDirection.Outgoing)
        {
            expenseRepository.Create(new Expense
            {
                Amount = notification.Amount,
                PaymentDate = notification.OccurredAt,
                CategoryId = categoryId,
                CapitalId = capital.Id,
                Purpose = purpose,
                BankExternalId = notification.ExternalId,
                CreatedBy = notification.CreatedBy
            });

            return;
        }

        incomeRepository.Create(new Income
        {
            Amount = notification.Amount,
            PaymentDate = notification.OccurredAt,
            CategoryId = categoryId,
            CapitalId = capital.Id,
            Purpose = purpose,
            BankExternalId = notification.ExternalId,
            CreatedBy = notification.CreatedBy
        });
    }

    private void Pair(BankNotification notification, Capital capital, Counterpart counterpart, CounterpartPool pool)
    {
        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;
        var sent = outgoing ? notification : counterpart.Notification;
        var received = outgoing ? counterpart.Notification : notification;
        var source = outgoing ? capital : counterpart.Capital;
        var destination = outgoing ? counterpart.Capital : capital;

        transferRepository.Create(new Transfer
        {
            Amount = sent.Amount,
            DestinationAmount = received.Amount,
            SourceCapitalId = source.Id,
            DestinationCapitalId = destination.Id,
            CreatedBy = notification.CreatedBy
        });

        if (counterpart.Notification.ImportStatus == BankImportStatus.Imported)
        {
            RemoveCountedRecord(counterpart.Notification, pool);
        }

        notification.ImportStatus = BankImportStatus.Imported;
        counterpart.Notification.ImportStatus = BankImportStatus.Imported;
        pool.Used.Add(counterpart.Notification);
    }

    private void RemoveCountedRecord(BankNotification notification, CounterpartPool pool)
    {
        if (notification.Direction == BankTransactionDirection.Outgoing)
        {
            if (pool.Expenses.Remove(notification.ExternalId, out var expense))
            {
                expenseRepository.Delete(expense);
            }

            return;
        }

        if (pool.Incomes.Remove(notification.ExternalId, out var income))
        {
            incomeRepository.Delete(income);
        }
    }

    private static Counterpart? FindCounterpart(BankNotification notification, Capital capital, CounterpartPool pool, TimeSpan window)
    {
        if (pool.Candidates.Count == 0)
        {
            return null;
        }

        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;

        if (outgoing && capital.OnlyForSavings)
        {
            return null;
        }

        var lowest = notification.OccurredAt - window;
        var highest = notification.OccurredAt + window;

        Counterpart? best = null;
        var bestGap = TimeSpan.MaxValue;

        for (var index = LowerBound(pool.Candidates, lowest); index < pool.Candidates.Count && pool.Candidates[index].OccurredAt <= highest; index++)
        {
            var candidate = pool.Candidates[index];
            var gap = (candidate.OccurredAt - notification.OccurredAt).Duration();

            if (gap >= bestGap || !pool.TryGetCapital(candidate, out var candidateCapital) || !CanPair(notification, candidate, candidateCapital, outgoing, pool, window))
            {
                continue;
            }

            best = new Counterpart(candidate, candidateCapital);
            bestGap = gap;
        }

        return best;
    }

    private static bool CanPair(BankNotification notification, BankNotification candidate, Capital candidateCapital, bool outgoing, CounterpartPool pool, TimeSpan window)
    {
        if (pool.Used.Contains(candidate) || !outgoing && candidateCapital.OnlyForSavings)
        {
            return false;
        }

        if (!OwnTransferRule.IsHistoryMatch(notification, candidate, window)
            || !Enum.TryParse<CurrencyType>(candidate.Currency, true, out var currency)
            || currency != candidateCapital.Currency)
        {
            return false;
        }

        return candidate.ImportStatus != BankImportStatus.Imported || pool.HasCountedRecord(candidate);
    }

    private static int LowerBound(IReadOnlyList<BankNotification> candidates, DateTimeOffset value)
    {
        var low = 0;
        var high = candidates.Count;

        while (low < high)
        {
            var middle = low + (high - low) / 2;

            if (candidates[middle].OccurredAt < value)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private async Task<CounterpartPool> LoadPoolAsync(
        BankConnection connection,
        Capital capital,
        List<BankNotification> notifications,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        var others = (await capitalRepository
            .GetAllAsync(new OtherManagedCapitalsSpecification(connection.CreatedBy, capital.Id), cancellationToken)
            .ConfigureAwait(false))
            .Where(c => c.BankConnectionId is { } id && id != connection.Id)
            .GroupBy(c => c.BankConnectionId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        if (others.Count == 0)
        {
            return CounterpartPool.Empty();
        }

        var live = (await connectionRepository
            .GetAllAsync(new LinkedBankConnectionsSpecification(connection.CreatedBy, [.. others.Keys]), cancellationToken)
            .ConfigureAwait(false))
            .Select(c => c.Id)
            .ToHashSet();

        var capitals = others
            .Where(p => live.Contains(p.Key))
            .ToDictionary(p => p.Key, p => p.Value);

        if (capitals.Count == 0)
        {
            return CounterpartPool.Empty();
        }

        var from = notifications.Min(n => n.OccurredAt) - window;
        var to = notifications.Max(n => n.OccurredAt) + window;

        var candidates = (await notificationRepository
            .GetAllAsync(new HistoryTransferCandidatesSpecification(connection.CreatedBy, [.. capitals.Keys], from, to), cancellationToken)
            .ConfigureAwait(false))
            .OrderBy(n => n.OccurredAt)
            .ToList();

        var capitalIds = capitals.Values.Select(c => c.Id).ToList();
        var counted = candidates.Exists(n => n.ImportStatus == BankImportStatus.Imported);

        var expenses = counted
            ? await LoadExpensesAsync(connection.CreatedBy, capitalIds, from, to, cancellationToken).ConfigureAwait(false)
            : [];

        var incomes = counted
            ? await LoadIncomesAsync(connection.CreatedBy, capitalIds, from, to, cancellationToken).ConfigureAwait(false)
            : [];

        return new CounterpartPool(candidates, capitals, expenses, incomes);
    }

    private async Task<Dictionary<string, Expense>> LoadExpensesAsync(string createdBy, List<int> capitalIds, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
        => (await expenseRepository
            .GetAllAsync(new ExpensesByBankExternalIdSpecification(createdBy, capitalIds, from, to), cancellationToken)
            .ConfigureAwait(false))
            .GroupBy(e => e.BankExternalId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    private async Task<Dictionary<string, Income>> LoadIncomesAsync(string createdBy, List<int> capitalIds, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken)
        => (await incomeRepository
            .GetAllAsync(new IncomesByBankExternalIdSpecification(createdBy, capitalIds, from, to), cancellationToken)
            .ConfigureAwait(false))
            .GroupBy(i => i.BankExternalId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    private enum Outcome
    {
        Imported = 0,
        Transferred = 1,
        Skipped = 2
    }

    private sealed record Counterpart(BankNotification Notification, Capital Capital);

    private sealed class CounterpartPool(
        IReadOnlyList<BankNotification> candidates,
        IReadOnlyDictionary<int, Capital> capitals,
        Dictionary<string, Expense> expenses,
        Dictionary<string, Income> incomes)
    {
        public IReadOnlyList<BankNotification> Candidates { get; } = candidates;

        public Dictionary<string, Expense> Expenses { get; } = expenses;

        public Dictionary<string, Income> Incomes { get; } = incomes;

        public HashSet<BankNotification> Used { get; } = new(ReferenceEqualityComparer.Instance);

        public static CounterpartPool Empty()
            => new([], new Dictionary<int, Capital>(), [], []);

        public bool TryGetCapital(BankNotification candidate, out Capital capital)
        {
            capital = null!;

            return candidate.BankConnectionId is { } id && capitals.TryGetValue(id, out capital!);
        }

        public bool HasCountedRecord(BankNotification candidate)
            => candidate.Direction == BankTransactionDirection.Outgoing
                ? Expenses.ContainsKey(candidate.ExternalId)
                : Incomes.ContainsKey(candidate.ExternalId);
    }
}
