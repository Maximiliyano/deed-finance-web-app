using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Deed.Infrastructure.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal abstract class GeneralRepository<TEntity>(IDeedDbContext context)
    where TEntity : Entity
{
    protected IDeedDbContext DbContext { get; } = context;
    protected readonly DbSet<TEntity> DbSet = context.Set<TEntity>();

    public async Task<IEnumerable<TEntity>> GetAllAsync(
        ISpecification<TEntity> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .ToListAsync(cancellationToken);

    public async Task<TEntity?> GetAsync(
        ISpecification<TEntity> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .SingleOrDefaultAsync(cancellationToken);

    public void Create(TEntity entity) =>
        DbSet.Add(entity);

    public void CreateRange(IEnumerable<TEntity> entities) =>
        DbSet.AddRange(entities);

    public void Update(TEntity entity) =>
        DbSet.Update(entity);

    public void UpdateRange(IEnumerable<TEntity> entities) =>
        DbSet.UpdateRange(entities);

    public void Delete(TEntity entity) => 
        DbSet.Remove(entity);

    public async Task<bool> AnyAsync(
        ISpecification<TEntity> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .AnyAsync(cancellationToken);

    public async Task<int> CountAsync(
        ISpecification<TEntity> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .CountAsync(cancellationToken);

    protected IQueryable<TEntity> ApplySpecification(ISpecification<TEntity>? specification)
        => SpecificationEvaluator.GetQuery(DbSet, specification);
}
