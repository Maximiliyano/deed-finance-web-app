namespace Deed.Application.BankConnections.Service;

public interface IStatementMailSyncTrigger
{
    Task TriggerAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken);
}
