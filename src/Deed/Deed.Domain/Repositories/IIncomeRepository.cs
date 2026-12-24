using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface IIncomeRepository
{
    Task<IEnumerable<Income>> GetAllAsync(
        ISpecification<Income> specification,
        CancellationToken cancellationToken = default);

    Task<Income?> GetAsync(
        ISpecification<Income> specification,
        CancellationToken cancellationToken = default);

    void Create(Income income);

    void Update(Income income);

    void Delete(Income income);

    Task<int> CountAsync(
        ISpecification<Income> specification,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<string>> GetBankExternalIdsAsync(
        int capitalId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, int>> GetLiveBankRecordCategoriesAsync(
        string createdBy,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoryAmount>> GetTotalsByCategoryAsync(
        string createdBy,
        IReadOnlyCollection<int>? capitalIds,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CategoryPoint>> GetCategoryPointsAsync(
        string createdBy,
        IReadOnlyCollection<int>? capitalIds,
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd,
        CancellationToken cancellationToken = default);
}
