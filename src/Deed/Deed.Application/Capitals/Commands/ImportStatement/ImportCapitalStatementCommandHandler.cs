using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Responses;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Categories.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Application.Statements;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Capitals.Commands.ImportStatement;

internal sealed class ImportCapitalStatementCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    ICategoryRepository categoryRepository,
    IStatementParser parser,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ImportCapitalStatementCommand, StatementImportResponse>
{
    private const int DuplicateWindowDays = 2;
    private const int MaxPurposeLength = 255;

    public async Task<Result<StatementImportResponse>> Handle(ImportCapitalStatementCommand command, CancellationToken cancellationToken)
    {
        var capital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(command.CapitalId, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure<StatementImportResponse>(DomainErrors.General.NotFound(nameof(capital)));
        }

        if (capital.IsManaged)
        {
            return Result.Failure<StatementImportResponse>(DomainErrors.Capital.Managed);
        }

        var parsed = parser.Parse(command.Content);

        if (!parsed.IsSuccess)
        {
            return Result.Failure<StatementImportResponse>(parsed.Errors);
        }

        var statement = parsed.Value;
        var rows = await ClassifyAsync(statement, capital, cancellationToken).ConfigureAwait(false);
        var warnings = new List<string>(statement.Warnings);

        if (command.DryRun)
        {
            return Result.Success(ToResponse(command.DryRun, capital, statement, rows, 0, 0m, warnings));
        }

        var selected = rows
            .Where(r => r.Status is StatementRowStatus.New or StatementRowStatus.PossibleDuplicate)
            .Where(r => command.IncludeIds is null ? r.Status == StatementRowStatus.New : command.IncludeIds.Contains(r.Id))
            .ToList();

        var failure = await ValidateAsync(command, selected, statement, cancellationToken).ConfigureAwait(false);

        if (failure is not null)
        {
            return Result.Failure<StatementImportResponse>(failure);
        }

        var before = capital.Balance;
        var now = dateTimeProvider.UtcNow;

        foreach (var item in selected)
        {
            var date = item.Row.Date > now ? now : item.Row.Date;
            var purpose = Purpose(item.Row.Description);

            if (item.Row.Amount < 0)
            {
                expenseRepository.Create(new Expense
                {
                    Amount = -item.Row.Amount,
                    PaymentDate = date,
                    CategoryId = command.ExpenseCategoryId!.Value,
                    CapitalId = capital.Id,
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
                    CategoryId = command.IncomeCategoryId!.Value,
                    CapitalId = capital.Id,
                    Purpose = purpose,
                    BankExternalId = item.Id
                });
            }
        }

        switch (command.BalanceMode)
        {
            case StatementBalanceMode.Apply:
                capital.Balance += selected.Sum(s => s.Row.Amount);
                break;
            case StatementBalanceMode.SetClosing:
                capital.Balance = statement.ClosingBalance!.Value;
                break;
            case StatementBalanceMode.Leave:
            default:
                break;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Statement imported into capital {Id}: {Count} rows, balance mode {Mode}", capital.Id, selected.Count, command.BalanceMode);

        return Result.Success(ToResponse(command.DryRun, capital, statement, rows, selected.Count, capital.Balance - before, warnings));
    }

    private async Task<List<Error>?> ValidateAsync(
        ImportCapitalStatementCommand command,
        List<ClassifiedRow> selected,
        ParsedStatement statement,
        CancellationToken cancellationToken)
    {
        if (command.BalanceMode == StatementBalanceMode.SetClosing && statement.ClosingBalance is null)
        {
            return [DomainErrors.Statement.ClosingBalanceMissing];
        }

        if (selected.Any(s => s.Row.Amount > 0))
        {
            var error = await CheckCategoryAsync(command.IncomeCategoryId, CategoryType.Incomes, cancellationToken).ConfigureAwait(false);

            if (error is not null)
            {
                return [error];
            }
        }

        if (selected.Any(s => s.Row.Amount < 0))
        {
            var error = await CheckCategoryAsync(command.ExpenseCategoryId, CategoryType.Expenses, cancellationToken).ConfigureAwait(false);

            if (error is not null)
            {
                return [error];
            }
        }

        return null;
    }

    private async Task<Error?> CheckCategoryAsync(int? id, CategoryType type, CancellationToken cancellationToken)
    {
        if (id is null)
        {
            return DomainErrors.Bank.CategoryRequired;
        }

        var category = await categoryRepository
            .GetAsync(new CategoryByIdSpecification(id.Value), cancellationToken)
            .ConfigureAwait(false);

        if (category is null)
        {
            return DomainErrors.General.NotFound(nameof(category));
        }

        return category.Type == type ? null : DomainErrors.Bank.CategoryTypeMismatch;
    }

    private async Task<List<ClassifiedRow>> ClassifyAsync(ParsedStatement statement, Capital capital, CancellationToken cancellationToken)
    {
        var ids = StatementRowIds.Create(statement.Rows);
        var known = new HashSet<string>(await expenseRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false), StringComparer.Ordinal);
        known.UnionWith(await incomeRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false));

        var from = statement.Rows.Min(r => r.Date).AddDays(-DuplicateWindowDays);
        var to = statement.Rows.Max(r => r.Date).AddDays(DuplicateWindowDays);
        var manualExpenses = (await expenseRepository
            .GetAllAsync(new UnlinkedExpensesInRangeSpecification(user.Id, capital.Id, from, to), cancellationToken)
            .ConfigureAwait(false)).ToList();
        var manualIncomes = (await incomeRepository
            .GetAllAsync(new UnlinkedIncomesInRangeSpecification(user.Id, capital.Id, from, to), cancellationToken)
            .ConfigureAwait(false)).ToList();

        var now = dateTimeProvider.UtcNow;
        var result = new List<ClassifiedRow>(statement.Rows.Count);

        for (var index = 0; index < statement.Rows.Count; index++)
        {
            var row = statement.Rows[index];
            var id = ids[index];
            var status = StatusOf(row, id, known, capital, now, manualExpenses, manualIncomes);

            result.Add(new ClassifiedRow(row, id, status));
        }

        return result;
    }

    private static StatementRowStatus StatusOf(
        StatementRow row,
        string id,
        HashSet<string> known,
        Capital capital,
        DateTimeOffset now,
        List<Expense> manualExpenses,
        List<Income> manualIncomes)
    {
        if (known.Contains(id))
        {
            return StatementRowStatus.Duplicate;
        }

        if (row.Currency is not null && !string.Equals(row.Currency, capital.Currency.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return StatementRowStatus.CurrencyMismatch;
        }

        if (row.Date.UtcDateTime.Date > now.UtcDateTime.Date)
        {
            return StatementRowStatus.FutureDate;
        }

        if (row.Amount < 0 && capital.OnlyForSavings)
        {
            return StatementRowStatus.SavingsOnly;
        }

        return TakeManualMatch(row, manualExpenses, manualIncomes) ? StatementRowStatus.PossibleDuplicate : StatementRowStatus.New;
    }

    private static bool TakeManualMatch(StatementRow row, List<Expense> expenses, List<Income> incomes)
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

    private static StatementImportResponse ToResponse(
        bool dryRun,
        Capital capital,
        ParsedStatement statement,
        List<ClassifiedRow> rows,
        int imported,
        decimal balanceChange,
        List<string> warnings)
        => new(
            dryRun,
            capital.Currency.ToString(),
            statement.AccountIban,
            statement.ClosingBalance,
            capital.Balance,
            imported,
            balanceChange,
            [.. rows.Select(r => new StatementRowResponse(
                r.Id,
                r.Row.Date,
                r.Row.Description,
                r.Row.Amount,
                r.Row.Currency ?? capital.Currency.ToString(),
                r.Row.Balance,
                r.Status.ToString()))],
            warnings);

    private static string? Purpose(string description)
    {
        var text = description.Trim();

        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= MaxPurposeLength ? text : text[..MaxPurposeLength];
    }

    private sealed record ClassifiedRow(StatementRow Row, string Id, StatementRowStatus Status);
}
