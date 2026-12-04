using System.Linq.Expressions;
using Deed.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal static class DeletedQueryExtensions
{
    public static IQueryable<TEntity> Newest<TEntity>(
        this IQueryable<TEntity> query,
        int limit)
        where TEntity : class, ISoftDeletableEntity
        => query.OrderByDescending(e => e.DeletedAt).Take(limit);
}
