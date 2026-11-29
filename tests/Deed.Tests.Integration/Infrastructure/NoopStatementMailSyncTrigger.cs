using Deed.Application.BankConnections.Service;

namespace Deed.Tests.Integration.Infrastructure;

internal sealed class NoopStatementMailSyncTrigger : IStatementMailSyncTrigger
{
    public Task TriggerAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken) => Task.CompletedTask;
}
