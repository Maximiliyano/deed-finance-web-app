using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Application.TransferRequests;
using Deed.Domain.Constants;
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
    private const int MaxAmountsPerQuery = 500;
    private const string UserLabelPrefix = "Deed user ";
    private const string UserLabelSeparator = " · ";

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

        var recorded = new HashSet<string>(
            await expenseRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false),
            StringComparer.Ordinal);
        recorded.UnionWith(await incomeRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false));

        var counts = new int[3];

        foreach (var batch in notifications.Chunk(BatchSize))
        {
            foreach (var notification in batch)
            {
                if (recorded.Contains(notification.ExternalId))
                {
                    notification.ImportStatus = BankImportStatus.Imported;
                    counts[(int)Outcome.Skipped]++;

                    continue;
                }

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

    public async Task<BankHistoryImportResult> RematchAsync(BankConnection connection, CancellationToken cancellationToken)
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

        var imported = (await notificationRepository
            .GetAllAsync(new ImportedBankNotificationsSpecification(connection.CreatedBy, connection.Id), cancellationToken)
            .ConfigureAwait(false)).ToList();

        if (imported.Count == 0)
        {
            return BankHistoryImportResult.Empty;
        }

        var window = TimeSpan.FromMinutes(Math.Max(options.Value.HistoryWindowMinutes, 0));
        var from = imported.Min(n => n.OccurredAt) - window;
        var to = imported.Max(n => n.OccurredAt) + window;
        var ownExpenses = await LoadExpensesAsync(connection.CreatedBy, [capital.Id], from, to, cancellationToken).ConfigureAwait(false);
        var ownIncomes = await LoadIncomesAsync(connection.CreatedBy, [capital.Id], from, to, cancellationToken).ConfigureAwait(false);

        var counted = imported
            .Where(n => n.Direction == BankTransactionDirection.Outgoing
                ? ownExpenses.ContainsKey(n.ExternalId)
                : ownIncomes.ContainsKey(n.ExternalId))
            .ToList();

        if (counted.Count == 0)
        {
            return BankHistoryImportResult.Empty;
        }

        var pool = await LoadPoolAsync(connection, capital, counted, window, cancellationToken).ConfigureAwait(false);
        var transfers = 0;
        var unmatched = new List<BankNotification>();

        foreach (var notification in counted)
        {
            var counterpart = FindCounterpart(notification, capital, pool, window);

            if (counterpart is null)
            {
                unmatched.Add(notification);

                continue;
            }

            Pair(notification, capital, counterpart, pool);

            if (notification.Direction == BankTransactionDirection.Outgoing)
            {
                expenseRepository.Delete(ownExpenses[notification.ExternalId]);
            }
            else
            {
                incomeRepository.Delete(ownIncomes[notification.ExternalId]);
            }

            transfers++;
        }

        var linked = await LinkToOtherUsersAsync(connection.CreatedBy, unmatched, ownExpenses, ownIncomes, window, cancellationToken).ConfigureAwait(false);

        if (transfers == 0 && linked == 0)
        {
            return BankHistoryImportResult.Empty;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Bank records of {User} ({Label}) matched: {Transfers} own transfer(s) replaced an expense and an income, {Linked} record(s) linked to another Deed user",
            connection.CreatedBy,
            connection.Label,
            transfers,
            linked);

        return new BankHistoryImportResult(0, transfers, 0, linked);
    }

    private async Task<int> LinkToOtherUsersAsync(
        string userId,
        List<BankNotification> unmatched,
        Dictionary<string, Expense> ownExpenses,
        Dictionary<string, Income> ownIncomes,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        var open = unmatched
            .Where(n => !IsLinked(RecordPurpose(n, ownExpenses, ownIncomes)))
            .ToList();

        if (open.Count == 0)
        {
            return 0;
        }

        var from = open.Min(n => n.OccurredAt) - window;
        var to = open.Max(n => n.OccurredAt) + window;
        var found = new List<CrossUserCandidate>();

        foreach (var amounts in open.Select(n => n.Amount).Distinct().Chunk(MaxAmountsPerQuery))
        {
            found.AddRange(await notificationRepository
                .GetCrossUserCandidatesAsync(userId, amounts, from, to, cancellationToken)
                .ConfigureAwait(false));
        }

        var linked = 0;

        foreach (var notification in open)
        {
            var match = found
                .Where(c => string.Equals(c.Notification.Currency, notification.Currency, StringComparison.OrdinalIgnoreCase)
                    && c.Notification.Amount == notification.Amount
                    && OwnTransferRule.IsHistoryMatch(notification, c.Notification, window))
                .OrderBy(c => (c.Notification.OccurredAt - notification.OccurredAt).Duration())
                .FirstOrDefault();

            if (match is null)
            {
                continue;
            }

            var label = EmailMasker.Mask(match.Email) ?? "another user";

            if (notification.Direction == BankTransactionDirection.Outgoing)
            {
                var expense = ownExpenses[notification.ExternalId];
                expense.Purpose = WithUserLabel(expense.Purpose, label);
            }
            else
            {
                var income = ownIncomes[notification.ExternalId];
                income.Purpose = WithUserLabel(income.Purpose, label);
            }

            linked++;
        }

        return linked;
    }

    private static string? RecordPurpose(BankNotification notification, Dictionary<string, Expense> expenses, Dictionary<string, Income> incomes)
        => notification.Direction == BankTransactionDirection.Outgoing
            ? expenses[notification.ExternalId].Purpose
            : incomes[notification.ExternalId].Purpose;

    private static bool IsLinked(string? purpose)
        => purpose?.Contains(UserLabelPrefix, StringComparison.Ordinal) == true;

    internal static string WithUserLabel(string? purpose, string label)
    {
        var suffix = $"{UserLabelPrefix}{label}";

        if (string.IsNullOrWhiteSpace(purpose))
        {
            return suffix;
        }

        if (IsLinked(purpose))
        {
            return purpose;
        }

        var room = ValidationConstants.MaxLengthPurpose - suffix.Length - UserLabelSeparator.Length;

        if (room <= 0)
        {
            return suffix;
        }

        var text = purpose.Length <= room ? purpose : purpose[..room];

        return $"{text}{UserLabelSeparator}{suffix}";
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
            ?? (outgoing ? connection.ExpenseCategoryId : connection.IncomeCategoryId)
            ?? (await suggester.FallbackAsync(notification, cancellationToken).ConfigureAwait(false))?.Id;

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
