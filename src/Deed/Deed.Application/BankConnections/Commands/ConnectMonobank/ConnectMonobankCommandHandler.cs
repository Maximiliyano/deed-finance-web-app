using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankConnections.Service;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Commands.ConnectMonobank;

internal sealed class ConnectMonobankCommandHandler(
    IMonobankService bank,
    IDateTimeProvider dateTimeProvider,
    IBankConnectionConnector connector)
    : ICommandHandler<ConnectMonobankCommand>
{
    private const string DefaultLabel = "Monobank";
    private const int MaxIbanLength = 34;

    public async Task<Result> Handle(
        ConnectMonobankCommand command,
        CancellationToken cancellationToken)
    {
        var token = command.Token.Trim();
        var accountId = command.AccountId.Trim();
        var iban = BankConnectionExtensions.NormalizeIban(command.Iban);

        if (iban.Length == 0)
        {
            iban = accountId.Length <= MaxIbanLength ? accountId : accountId[..MaxIbanLength];
        }

        var now = dateTimeProvider.UtcNow;

        var check = await bank
            .GetTransactionsAsync(token, accountId, now.AddDays(-BankConnectionConnector.RecentHistoryDays), now, cancellationToken)
            .ConfigureAwait(false);

        if (!check.IsSuccess && !check.Errors.Contains(DomainErrors.Bank.RateLimited))
        {
            return Result.Failure(check.Errors);
        }

        IReadOnlyCollection<BankTransaction> history = check.IsSuccess ? check.Value : [];

        return await connector.ConnectAsync(
            new BankConnectionDraft(
                BankProvider.Monobank,
                token,
                iban,
                accountId,
                DefaultLabel,
                command.Label,
                command.Currency,
                history,
                check.IsSuccess ? now.AddDays(-BankConnectionConnector.RecentHistoryDays) : now,
                command.GenerateCapital,
                command.Balance),
            cancellationToken).ConfigureAwait(false);
    }
}
