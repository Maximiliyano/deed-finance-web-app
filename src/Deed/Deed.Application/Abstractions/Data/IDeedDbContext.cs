using Deed.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Deed.Application.Abstractions.Data;

public interface IDeedDbContext
{
    DbSet<Capital> Capitals { get; }

    DbSet<Expense> Expenses { get; }

    DbSet<Income> Incomes { get; }

    DbSet<Transfer> Transfers { get; }

    DbSet<Goal> Goals { get; }

    DbSet<Debt> Debts { get; }

    DbSet<UtilityBill> UtilityBills { get; }

    DbSet<BankConnection> BankConnections { get; }

    DbSet<BankRule> BankRules { get; }

    DbSet<BankContact> BankContacts { get; }

    DbSet<BankContactIdentifier> BankContactIdentifiers { get; }

    DbSet<UserDevice> UserDevices { get; }

    DbSet<Domain.Entities.UserSettings> UserSettings { get; }

    DbSet<TEntity> Set<TEntity>()
        where TEntity : Entity;

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
