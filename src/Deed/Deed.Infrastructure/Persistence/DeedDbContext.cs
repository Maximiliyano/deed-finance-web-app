using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Deed.Infrastructure.Persistence.Postgres;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Deed.Infrastructure.Persistence;

public sealed class DeedDbContext(DbContextOptions<DeedDbContext> options)
    : DbContext(options),
        IDeedDbContext,
        IUnitOfWork,
        IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

    public DbSet<Capital> Capitals { get; set; }

    public DbSet<Expense> Expenses { get; set; }

    public DbSet<Income> Incomes { get; set; }

    public DbSet<Category> Categories { get; set; }

    public DbSet<Transfer> Transfers { get; set; }

    public DbSet<Exchange> Exchanges { get; set; }

    public DbSet<Tag> Tags { get; set; }

    public DbSet<ExpenseTag> ExpenseTags { get; set; }

    public DbSet<IncomeTag> IncomeTags { get; set; }

    public DbSet<UserSettings> UserSettings { get; set; }

    public DbSet<BudgetEstimation> BudgetEstimations { get; set; }

    public DbSet<Goal> Goals { get; set; }

    public DbSet<Debt> Debts { get; set; }

    public DbSet<UtilityBill> UtilityBills { get; set; }

    public DbSet<BankConnection> BankConnections { get; set; }

    public DbSet<BankAccount> BankAccounts { get; set; }

    public DbSet<BankRule> BankRules { get; set; }

    public DbSet<BankContact> BankContacts { get; set; }

    public DbSet<BankContactIdentifier> BankContactIdentifiers { get; set; }

    public DbSet<BankNotification> BankNotifications { get; set; }


    public DbSet<TransferRequest> TransferRequests { get; set; }

    public new DbSet<TEntity> Set<TEntity>()
        where TEntity : Entity
            => base.Set<TEntity>();

    public async Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
        => await Database.BeginTransactionAsync(cancellationToken);

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);

        if (Database.IsNpgsql())
        {
            configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(AssemblyReference.Assembly);

        if (Database.IsNpgsql())
        {
            builder.ApplyPostgresConventions();
        }
    }
}
