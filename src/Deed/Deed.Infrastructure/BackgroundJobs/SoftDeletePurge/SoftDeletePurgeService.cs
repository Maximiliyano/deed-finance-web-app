using Deed.Application.Abstractions.Data;
using Deed.Application.Abstractions.Settings;
using Deed.Application.DeletedItems;
using Deed.Domain.Entities;
using Deed.Domain.Providers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.SoftDeletePurge;

internal sealed class SoftDeletePurgeService(
    IDeedDbContext context,
    IDateTimeProvider dateTimeProvider,
    IOptions<SoftDeleteSettings> options)
    : ISoftDeletePurgeService
{
    public async Task<int> PurgeAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = dateTimeProvider.UtcNow.AddMonths(-options.Value.RetentionMonths);
        var purged = 0;

        purged += await Expired<ExpenseTag>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<IncomeTag>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<Expense>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<Income>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<Transfer>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<UtilityBill>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<Debt>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<BudgetEstimation>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<Goal>(cutoff).ExecuteDeleteAsync(cancellationToken);

        var billCapitalIds = await context.Set<UtilityBill>().IgnoreQueryFilters()
            .Select(b => b.CapitalId).Distinct().ToListAsync(cancellationToken);

        purged += await Expired<Capital>(cutoff)
            .Where(c => !c.Expenses.Any() && !c.Incomes.Any() && !c.TransfersIn.Any() && !c.TransfersOut.Any())
            .Where(c => !billCapitalIds.Contains(c.Id))
            .ExecuteDeleteAsync(cancellationToken);

        var billCategoryIds = await context.Set<UtilityBill>().IgnoreQueryFilters()
            .Select(b => b.CategoryId).Distinct().ToListAsync(cancellationToken);

        purged += await Expired<Category>(cutoff)
            .Where(c => !c.Expenses.Any() && !c.Incomes.Any())
            .Where(c => !billCategoryIds.Contains(c.Id))
            .ExecuteDeleteAsync(cancellationToken);

        purged += await Expired<BankConnection>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<UserDevice>(cutoff).ExecuteDeleteAsync(cancellationToken);
        purged += await Expired<Exchange>(cutoff).ExecuteDeleteAsync(cancellationToken);

        Log.Information("Soft delete purge removed {Count} records deleted before {Cutoff:u}", purged, cutoff);

        return purged;
    }

    private IQueryable<TEntity> Expired<TEntity>(DateTimeOffset cutoff)
        where TEntity : Entity, ISoftDeletableEntity
        => context.Set<TEntity>()
            .IgnoreQueryFilters()
            .Where(e => e.IsDeleted && e.DeletedAt < cutoff);
}
