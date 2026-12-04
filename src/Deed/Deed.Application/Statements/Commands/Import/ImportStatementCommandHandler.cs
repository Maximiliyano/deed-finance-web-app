using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Statements.Commands.Import;

internal sealed class ImportStatementCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    ICategoryRepository categoryRepository,
    IStatementParser parser,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ImportStatementCommand, StatementImportResponse>
{
    private const int DuplicateWindowDays = 2;
    private const int MaxPurposeLength = 255;

    public async Task<Result<StatementImportResponse>> Handle(
        ImportStatementCommand command,
        CancellationToken cancellationToken)
    {
        var parsed = parser.Parse(command.Content);

        if (!parsed.IsSuccess)
        {
            return Result.Failure<StatementImportResponse>(parsed.Errors);
        }

        var statement = parsed.Value;
        var ids = StatementRowIds.Create(statement.Rows);
        var plans = new List<CardPlan>();

        foreach (var card in StatementCards.Group(statement.Rows))
        {
            var target = command.Targets.FirstOrDefault(t => string.Equals(t.Card.Trim(), card.Card, StringComparison.OrdinalIgnoreCase));
            var plan = await PlanAsync(card, target, statement, ids, cancellationToken).ConfigureAwait(false);

            if (!plan.IsSuccess)
            {
                return Result.Failure<StatementImportResponse>(plan.Errors);
            }

            plans.Add(plan.Value);
        }

        var newNames = plans.Where(p => p.Target?.NewCapitalName is not null).Select(p => p.Target!.NewCapitalName!.Trim().ToUpperInvariant()).ToList();

        if (newNames.Distinct().Count() != newNames.Count)
        {
            return Result.Failure<StatementImportResponse>(ValidationErrors.Capital.AlreadyExists);
        }

        if (command.DryRun)
        {
            return Result.Success(Respond(command.DryRun, plans, statement));
        }

        return await ImportAsync(command, plans, statement, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<StatementImportResponse>> ImportAsync(
        ImportStatementCommand command,
        List<CardPlan> plans,
        ParsedStatement statement,
        CancellationToken cancellationToken)
    {
        foreach (var plan in plans.Where(p => p.Target is not null))
        {
            foreach (var item in plan.Rows)
            {
                item.Selected = plan.Target is not null
                    && item.Status is StatementRowStatus.New or StatementRowStatus.PossibleDuplicate
                    && (command.IncludeIds is null ? item.Status == StatementRowStatus.New : command.IncludeIds.Contains(item.Id));
            }

            if (plan.Target!.BalanceMode == StatementBalanceMode.SetClosing && plan.Card.ClosingBalance is null)
            {
                return Result.Failure<StatementImportResponse>(DomainErrors.Statement.ClosingBalanceMissing);
            }
        }

        var categories = new CategoryLookup(categoryRepository, command.IncomeCategoryId, command.ExpenseCategoryId);
        var selected = plans.SelectMany(p => p.Rows).Where(r => r.Selected).ToList();

        foreach (var item in selected)
        {
            var failure = await categories.ResolveAsync(item, cancellationToken).ConfigureAwait(false);

            if (failure is not null)
            {
                return Result.Failure<StatementImportResponse>(failure);
            }
        }

        var now = dateTimeProvider.UtcNow;

        foreach (var plan in plans.Where(p => p.Target is not null))
        {
            var capital = plan.Capital;

            if (plan.Target!.NewCapitalName is { } name)
            {
                capital = new Capital
                {
                    Name = name.Trim(),
                    Balance = 0m,
                    Currency = Enum.Parse<CurrencyType>(plan.Card.Currency!, true),
                    IncludeInTotal = true
                };
                capitalRepository.Create(capital);
                plan.Capital = capital;
                plan.Created = true;
            }

            var before = capital!.Balance;
            var imported = plan.Rows.Where(r => r.Selected).ToList();

            foreach (var item in imported)
            {
                Create(item, capital, now);
            }

            capital.Balance = plan.Target.BalanceMode switch
            {
                StatementBalanceMode.Apply => capital.Balance + imported.Sum(i => i.Row.Amount),
                StatementBalanceMode.SetClosing => plan.Card.ClosingBalance!.Value,
                _ => capital.Balance
            };

            plan.Imported = imported.Count;
            plan.BalanceChange = capital.Balance - before;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Statement imported: {Rows} rows into {Cards} cards", selected.Count, plans.Count(p => p.Target is not null));

        return Result.Success(Respond(false, plans, statement));
    }

    private void Create(
        ClassifiedRow item,
        Capital capital,
        DateTimeOffset now)
    {
        var date = item.Row.Date > now ? now : item.Row.Date;
        var purpose = Purpose(item.Row);
        var existing = capital.Id > 0;

        if (item.Row.Amount < 0)
        {
            expenseRepository.Create(new Expense
            {
                Amount = -item.Row.Amount,
                PaymentDate = date,
                CategoryId = item.CategoryId!.Value,
                CapitalId = existing ? capital.Id : 0,
                Capital = existing ? null : capital,
                Purpose = purpose,
                BankExternalId = item.Id
            });
        }
        else
        {
            incomeRepository.Create(new Income
            {
                Amount = item.Row.Amount,
                PaymentDate = date,
                CategoryId = item.CategoryId!.Value,
                CapitalId = existing ? capital.Id : 0,
                Capital = existing ? null : capital,
                Purpose = purpose,
                BankExternalId = item.Id
            });
        }
    }

    private async Task<Result<CardPlan>> PlanAsync(
        StatementCard card,
        StatementCardTarget? target,
        ParsedStatement statement,
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken)
    {
        Capital? capital = null;

        if (target?.CapitalId is { } capitalId)
        {
            capital = await capitalRepository
                .GetAsync(new CapitalByIdSpecification(capitalId, user.Id, tracking: true), cancellationToken)
                .ConfigureAwait(false);

            if (capital is null)
            {
                return Result.Failure<CardPlan>(DomainErrors.General.NotFound(nameof(capital)));
            }

            if (capital.IsManaged)
            {
                return Result.Failure<CardPlan>(DomainErrors.Capital.Managed);
            }
        }
        else if (target?.NewCapitalName is { } name)
        {
            if (!Enum.TryParse<CurrencyType>(card.Currency, true, out var currency) || currency == CurrencyType.None)
            {
                return Result.Failure<CardPlan>(DomainErrors.Statement.UnknownCurrency);
            }

            var exists = await capitalRepository
                .AnyAsync(new CapitalByNameSpecification(name.Trim(), user.Id), cancellationToken)
                .ConfigureAwait(false);

            if (exists)
            {
                return Result.Failure<CardPlan>(ValidationErrors.Capital.AlreadyExists);
            }
        }

        var rows = await ClassifyAsync(card, capital, statement, ids, cancellationToken).ConfigureAwait(false);

        return Result.Success(new CardPlan(card, target, capital, rows));
    }

    private async Task<List<ClassifiedRow>> ClassifyAsync(
        StatementCard card,
        Capital? capital,
        ParsedStatement statement,
        IReadOnlyList<string> ids,
        CancellationToken cancellationToken)
    {
        var known = new HashSet<string>(StringComparer.Ordinal);
        List<Expense> manualExpenses = [];
        List<Income> manualIncomes = [];

        if (capital is not null)
        {
            known.UnionWith(await expenseRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false));
            known.UnionWith(await incomeRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false));

            var dates = card.RowIndexes.Select(i => statement.Rows[i].Date).ToList();
            var from = dates.Min().AddDays(-DuplicateWindowDays);
            var to = dates.Max().AddDays(DuplicateWindowDays);

            manualExpenses = [.. await expenseRepository
                .GetAllAsync(new UnlinkedExpensesInRangeSpecification(user.Id, capital.Id, from, to), cancellationToken)
                .ConfigureAwait(false)];
            manualIncomes = [.. await incomeRepository
                .GetAllAsync(new UnlinkedIncomesInRangeSpecification(user.Id, capital.Id, from, to), cancellationToken)
                .ConfigureAwait(false)];
        }

        var now = dateTimeProvider.UtcNow;

        return [.. card.RowIndexes.Select(i => new ClassifiedRow(
            statement.Rows[i],
            ids[i],
            StatusOf(statement.Rows[i], ids[i], known, card, capital, now, manualExpenses, manualIncomes)))];
    }

    private static StatementRowStatus StatusOf(
        StatementRow row,
        string id,
        HashSet<string> known,
        StatementCard card,
        Capital? capital,
        DateTimeOffset now,
        List<Expense> manualExpenses,
        List<Income> manualIncomes)
    {
        var expected = capital?.Currency.ToString() ?? card.Currency;

        if (known.Contains(id))
        {
            return StatementRowStatus.Duplicate;
        }

        if (row.Currency is not null && expected is not null && !string.Equals(row.Currency, expected, StringComparison.OrdinalIgnoreCase))
        {
            return StatementRowStatus.CurrencyMismatch;
        }

        if (row.Date.UtcDateTime.Date > now.UtcDateTime.Date)
        {
            return StatementRowStatus.FutureDate;
        }

        if (row.Amount < 0 && capital is { OnlyForSavings: true })
        {
            return StatementRowStatus.SavingsOnly;
        }

        return TakeManualMatch(row, manualExpenses, manualIncomes) ? StatementRowStatus.PossibleDuplicate : StatementRowStatus.New;
    }

    private static bool TakeManualMatch(
        StatementRow row,
        List<Expense> expenses,
        List<Income> incomes)
    {
        var window = TimeSpan.FromDays(DuplicateWindowDays);

        if (row.Amount < 0)
        {
            var expense = expenses.Find(e => e.Amount == -row.Amount && (e.PaymentDate - row.Date).Duration() <= window);

            return expense is not null && expenses.Remove(expense);
        }

        var income = incomes.Find(i => i.Amount == row.Amount && (i.PaymentDate - row.Date).Duration() <= window);

        return income is not null && incomes.Remove(income);
    }

    private static StatementImportResponse Respond(
        bool dryRun,
        List<CardPlan> plans,
        ParsedStatement statement)
        => new(
            dryRun,
            plans.Sum(p => p.Imported),
            [.. plans.Select(p => new StatementCardResponse(
                p.Card.Card,
                p.Card.Currency,
                p.Card.ClosingBalance,
                p.Capital?.Id is > 0 ? p.Capital.Id : null,
                p.Capital?.Name ?? p.Target?.NewCapitalName?.Trim(),
                p.Created || p.Target?.NewCapitalName is not null,
                p.Capital?.Balance,
                p.Imported,
                p.BalanceChange,
                [.. p.Rows.Select(r => new StatementRowResponse(
                    r.Id,
                    r.Row.Date,
                    r.Row.Description,
                    r.Row.Category,
                    r.Row.Amount,
                    r.Row.Currency,
                    r.Row.OriginalAmount,
                    r.Row.OriginalCurrency,
                    r.Row.Balance,
                    r.Status.ToString()))]))],
            statement.Warnings);

    private static string? Purpose(StatementRow row)
    {
        var text = row.Description.Trim();

        if (row.OriginalAmount is { } original
            && row.OriginalCurrency is { } currency
            && !string.Equals(currency, row.Currency, StringComparison.OrdinalIgnoreCase))
        {
            text = $"{text} ({Math.Abs(original):0.##} {currency})".Trim();
        }

        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= MaxPurposeLength ? text : text[..MaxPurposeLength];
    }
}
