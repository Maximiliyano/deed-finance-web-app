using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface ICapitalRepository
{
    Task<IEnumerable<Capital>> GetAllAsync(
        ISpecification<Capital> specification,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CapitalSummary>> GetSummariesAsync(
        ISpecification<Capital> specification,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CapitalPeriodTotals>> GetPeriodTotalsAsync(
        ISpecification<Capital> specification,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        CancellationToken cancellationToken = default);

    Task<Capital?> GetAsync(
        ISpecification<Capital> specification,
        CancellationToken cancellationToken = default);

    Task<CapitalReferenceCounts> GetReferenceCountsAsync(
        int id,
        CancellationToken cancellationToken = default);

    Task<CapitalReferences> GetReferencesAsync(
        int id,
        CancellationToken cancellationToken = default);

    void Create(Capital capital);

    void Update(Capital capital);

    Task<bool> PatchIncludeInTotalAsync(
        int id,
        bool includeInTotal,
        string createdBy,
        CancellationToken cancellationToken);

    Task<bool> PatchSavingsOnlyAsync(
        int id,
        bool onlyForSavings,
        string createdBy,
        CancellationToken cancellationToken);

    Task UpdateOrderIndexesAsync(
        IList<(int Id, int OrderIndex)> capitals,
        string createdBy,
        CancellationToken cancellationToken);

    void Delete(Capital capital);

    Task<bool> AnyAsync(
        ISpecification<Capital> specification,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        ISpecification<Capital> specification,
        CancellationToken cancellationToken = default);
}
