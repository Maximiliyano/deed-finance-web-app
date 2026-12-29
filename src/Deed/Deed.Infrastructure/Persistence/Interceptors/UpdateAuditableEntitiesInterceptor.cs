using Deed.Application.Auth;
using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Domain.Providers;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Infrastructure.Persistence.Interceptors;

internal sealed class UpdateAuditableEntitiesInterceptor(
    IDateTimeProvider dateTimeProvider,
    IHttpContextAccessor accessor)
    : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            SoftDeleteAuditableEntities(eventData.Context);

            UpdateAuditableEntities(eventData.Context);
        }

        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void SoftDeleteAuditableEntities(DbContext context)
    {
        var now = dateTimeProvider.UtcNow;

        var entries = context
            .ChangeTracker
            .Entries<ISoftDeletableEntity>()
            .Where(e => e.State is EntityState.Deleted or EntityState.Modified)
            .ToList();

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Deleted)
            {
                entry.Entity.IsDeleted = true;
                entry.State = EntityState.Modified;
            }

            if (entry.Entity.IsDeleted)
            {
                entry.Entity.DeletedAt ??= now;
            }
            else
            {
                entry.Entity.DeletedAt = null;
            }
        }
    }

    private void UpdateAuditableEntities(DbContext context)
    {
        var entries = context
            .ChangeTracker
            .Entries<IAuditableEntity>()
            .Where(e => e.State == EntityState.Added || e.State == EntityState.Modified)
            .ToList();

        var user = accessor.HttpContext?.RequestServices.GetService<IUser>();
        var actorId = user?.ActorId ?? SystemUser.Name;
        var ownerId = user?.Id ?? SystemUser.Name;
        var now = dateTimeProvider.UtcNow;

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                if (string.IsNullOrEmpty(entry.Entity.CreatedBy))
                {
                    SetCurrentPropertyValue(entry, nameof(IAuditableEntity.CreatedBy), ownerId);
                }

                SetCurrentPropertyValue(entry, nameof(IAuditableEntity.CreatedAt), now);
            }
            else
            {
                SetCurrentPropertyValue(entry, nameof(IAuditableEntity.UpdatedBy), actorId);
                SetCurrentPropertyValue(entry, nameof(IAuditableEntity.UpdatedAt), now);
            }
        }
    }

    private static void SetCurrentPropertyValue(
        EntityEntry entry,
        string propertyName,
        object? value)
            => entry.Property(propertyName).CurrentValue = value;
}
