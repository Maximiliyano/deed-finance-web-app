using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface IBankRuleRepository
{
    Task<IReadOnlyList<BankRule>> GetByUserAsync(
        string createdBy,
        CancellationToken cancellationToken = default);

    Task<BankRule?> GetAsync(
        int id,
        string createdBy,
        CancellationToken cancellationToken = default);

    void Create(BankRule rule);

    void Delete(BankRule rule);
}
