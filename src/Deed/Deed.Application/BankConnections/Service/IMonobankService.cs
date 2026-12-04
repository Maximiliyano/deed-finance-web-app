using System.Text.Json;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Service;

public interface IMonobankService : IBankStatementProvider
{
    Task<Result<IReadOnlyList<MonobankAccount>>> GetAccountsAsync(
        string token,
        CancellationToken cancellationToken);

    Task<Result> SetWebhookAsync(
        string token,
        Uri webhookUrl,
        CancellationToken cancellationToken);

    MonobankWebhookEvent? ParseWebhook(JsonElement body);
}
