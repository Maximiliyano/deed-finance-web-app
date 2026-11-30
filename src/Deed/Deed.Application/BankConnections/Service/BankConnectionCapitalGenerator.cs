using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Responses;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class BankConnectionCapitalGenerator(
    IUser user,
    ICapitalRepository capitalRepository,
    IBankConnectionRepository connectionRepository,
    IBankAccountRepository accountRepository,
    IBankAccountRefreshService refreshService,
    IMonobankService monobank,
    ITokenProtector tokenProtector,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    IBankHistoryCapitalImporter historyImporter)
    : IBankConnectionCapitalGenerator
{
    private static readonly TimeSpan BalanceFreshness = TimeSpan.FromHours(1);

    public async Task<Result<BankCapitalGenerationResponse>> GenerateAsync(BankConnection connection, decimal? knownBalance, CancellationToken cancellationToken)
    {
        var existing = await capitalRepository
            .GetAsync(new ManagedCapitalByConnectionSpecification(connection.Id, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return Result.Failure<BankCapitalGenerationResponse>(DomainErrors.Bank.CapitalAlreadyGenerated);
        }

        var balance = knownBalance;
        var currencyName = connection.Currency;

        if (connection.Provider == BankProvider.PrivatAutoclient)
        {
            var account = await LoadPrivatAccountAsync(connection, cancellationToken).ConfigureAwait(false);

            balance ??= account?.Balance;
            currencyName = string.IsNullOrWhiteSpace(currencyName) ? account?.Currency : currencyName;
        }
        else if (connection.Provider == BankProvider.Monobank && balance is null)
        {
            var account = await LoadMonobankAccountAsync(connection, cancellationToken).ConfigureAwait(false);

            balance = account?.Balance;
            currencyName = string.IsNullOrWhiteSpace(currencyName) ? account?.Currency : currencyName;
        }

        if (!TryParseCurrency(currencyName, out var currency))
        {
            return Result.Failure<BankCapitalGenerationResponse>(DomainErrors.Bank.CapitalCurrencyUnknown);
        }

        var capital = await FindFormerCapitalAsync(connection, currency, cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            capital = new Capital
            {
                Name = CapitalName(connection),
                Balance = balance ?? 0m,
                Currency = currency,
                IncludeInTotal = true,
                IsManaged = true,
                BankConnectionId = connection.Id
            };

            capitalRepository.Create(capital);
        }
        else
        {
            capital.IsManaged = true;
            capital.BankConnectionId = connection.Id;
            capital.Balance = balance ?? capital.Balance;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        connection.CapitalId = capital.Id;
        connection.AutoImport = true;

        if (string.IsNullOrWhiteSpace(connection.Currency))
        {
            connection.Currency = currency.ToString();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Managed capital {Capital} linked to bank connection {Connection} of {User}", capital.Id, connection.Id, user.Id);

        var history = await ImportHistoryAsync(connection, cancellationToken).ConfigureAwait(false);
        var rematched = await RematchAsync(connection, cancellationToken).ConfigureAwait(false);

        return Result.Success(new BankCapitalGenerationResponse(capital.Id, history.Imported, history.Transfers + rematched.Transfers));
    }

    private async Task<BankHistoryImportResult> RematchAsync(BankConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            return await historyImporter.RematchAsync(connection, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Could not match the records of connection {Connection} with other cards", connection.Id);

            return BankHistoryImportResult.Empty;
        }
    }

    private async Task<Capital?> FindFormerCapitalAsync(BankConnection connection, CurrencyType currency, CancellationToken cancellationToken)
    {
        var former = (await connectionRepository
            .GetAllAsync(new FormerBankConnectionsSpecification(user.Id, connection.Provider, connection.AccountIban, connection.Id), cancellationToken)
            .ConfigureAwait(false))
            .Select(c => c.Id)
            .ToList();

        if (former.Count == 0)
        {
            return null;
        }

        return (await capitalRepository
            .GetAllAsync(new FormerManagedCapitalsSpecification(user.Id, former, currency, tracking: true), cancellationToken)
            .ConfigureAwait(false))
            .FirstOrDefault();
    }

    private async Task<BankHistoryImportResult> ImportHistoryAsync(BankConnection connection, CancellationToken cancellationToken)
    {
        try
        {
            return await historyImporter.ImportAsync(connection, null, true, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Could not add the stored bank history of connection {Connection} to its new capital", connection.Id);

            return BankHistoryImportResult.Empty;
        }
    }

    private async Task<BankAccount?> LoadPrivatAccountAsync(BankConnection connection, CancellationToken cancellationToken)
    {
        var account = await FindAccountAsync(connection, cancellationToken).ConfigureAwait(false);

        if (account?.Balance is not null && dateTimeProvider.UtcNow - account.LastRefreshedAt < BalanceFreshness)
        {
            return account;
        }

        await refreshService.RefreshUserAsync(user.Id, cancellationToken).ConfigureAwait(false);

        return await FindAccountAsync(connection, cancellationToken).ConfigureAwait(false) ?? account;
    }

    private async Task<BankAccount?> FindAccountAsync(BankConnection connection, CancellationToken cancellationToken)
        => (await accountRepository
            .GetAllAsync(new BankAccountsByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false))
            .FirstOrDefault(a => string.Equals(a.Iban, connection.AccountIban, StringComparison.OrdinalIgnoreCase));

    private async Task<MonobankAccount?> LoadMonobankAccountAsync(BankConnection connection, CancellationToken cancellationToken)
    {
        var secret = tokenProtector.Unprotect(connection.EncryptedToken);

        if (secret is null || connection.ProviderAccountId is null)
        {
            return null;
        }

        var accounts = await monobank.GetAccountsAsync(secret, cancellationToken).ConfigureAwait(false);

        if (!accounts.IsSuccess)
        {
            Log.Warning("Could not read the Monobank balance for connection {Connection}: {Reason}", connection.Id, accounts.Errors.FirstOrDefault()?.Code);

            return null;
        }

        return accounts.Value.FirstOrDefault(a => a.Id == connection.ProviderAccountId);
    }

    private static bool TryParseCurrency(string? name, out CurrencyType currency)
        => Enum.TryParse(name?.Trim(), true, out currency) && currency != CurrencyType.None && Enum.IsDefined(currency);

    private static string CapitalName(BankConnection connection)
    {
        var name = string.IsNullOrWhiteSpace(connection.Label) ? connection.Provider.ToString() : connection.Label.Trim();

        return name.Length <= ValidationConstants.MaxLengthName ? name : name[..ValidationConstants.MaxLengthName];
    }
}
