namespace Deed.Application.DeletedItems;

public interface ISoftDeletePurgeService
{
    Task<int> PurgeAsync(CancellationToken cancellationToken = default);
}
