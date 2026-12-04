using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface IBankContactRepository
{
    Task<IReadOnlyList<BankContact>> GetByUserAsync(
        string createdBy,
        CancellationToken cancellationToken = default);

    Task<BankContact?> GetAsync(
        int id,
        string createdBy,
        CancellationToken cancellationToken = default);

    void Create(BankContact contact);

    void Delete(BankContact contact);
}
