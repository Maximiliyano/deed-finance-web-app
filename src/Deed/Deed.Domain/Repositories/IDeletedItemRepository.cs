using System.Linq.Expressions;
using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface IDeletedItemRepository
{
    Task<DeletedRecords> GetAsync(
        string createdBy,
        DateTimeOffset deletedSince,
        int perKindLimit,
        CancellationToken cancellationToken = default);

    Task<TEntity?> GetAsync<TEntity>(
        int id,
        string createdBy,
        CancellationToken cancellationToken = default,
        params Expression<Func<TEntity, object?>>[] includes)
        where TEntity : Entity, IAuditableEntity, ISoftDeletableEntity;

    Task<CapitalReferences> GetDeletedWithCapitalAsync(
        int capitalId,
        DateTimeOffset deletedAt,
        string createdBy,
        CancellationToken cancellationToken = default);
}
