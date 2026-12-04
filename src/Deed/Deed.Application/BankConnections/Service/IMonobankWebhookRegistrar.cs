using Deed.Domain.Entities;

namespace Deed.Application.BankConnections.Service;

public interface IMonobankWebhookRegistrar
{
    bool IsEnabled { get; }

    TimeSpan FallbackSyncInterval { get; }

    Task<bool> RegisterAsync(
        BankConnection connection,
        string token,
        CancellationToken cancellationToken);
}
