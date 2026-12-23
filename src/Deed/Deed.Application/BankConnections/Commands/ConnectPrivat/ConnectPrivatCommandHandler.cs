using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankConnections.Service;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Commands.ConnectPrivat;

internal sealed class ConnectPrivatCommandHandler(
    IPrivatAutoclientService bank,
    IDateTimeProvider dateTimeProvider,
    IBankConnectionConnector connector)
    : ICommandHandler<ConnectPrivatCommand>
{
    private const string DefaultLabel = "Business";

    public async Task<Result> Handle(
        ConnectPrivatCommand command,
        CancellationToken cancellationToken)
    {
        var iban = BankConnectionExtensions.NormalizeIban(command.Iban);
        var token = command.Token.Trim();
        var now = dateTimeProvider.UtcNow;

        var check = await bank
            .GetTransactionsAsync(token, iban, now.AddDays(-BankConnectionConnector.RecentHistoryDays), now, cancellationToken)
            .ConfigureAwait(false);

        if (!check.IsSuccess)
        {
            return Result.Failure(check.Errors);
        }

        return await connector.ConnectAsync(
            new BankConnectionDraft(
                BankProvider.PrivatAutoclient,
                token,
                iban,
                null,
                DefaultLabel,
                command.Label,
                command.Currency,
                check.Value,
                now.AddDays(-BankConnectionConnector.RecentHistoryDays),
                command.GenerateCapital,
                null),
            cancellationToken).ConfigureAwait(false);
    }
}
