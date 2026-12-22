using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface IBankNotificationRepository
{
    Task<IEnumerable<BankNotification>> GetAllAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<BankNotification?> GetAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BankTransactionPoint>> GetPointsAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BankCounterpartyTotal>> GetCounterpartyTotalsAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetExternalIdsAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<DateTimeOffset?> GetOldestAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default);

    Task<int> SetCurrencyAsync(
        string createdBy,
        int connectionId,
        string currency,
        CancellationToken cancellationToken = default);

    Task<int> ReassignAsync(
        string createdBy,
        IReadOnlyCollection<string> externalIds,
        int connectionId,
        string? accountLabel,
        CancellationToken cancellationToken = default);

    Task<int> MarkReadAsync(
        string createdBy,
        IReadOnlyCollection<int>? ids,
        CancellationToken cancellationToken = default);

    Task<int> DeleteByConnectionsAsync(
        string createdBy,
        IReadOnlyCollection<int> connectionIds,
        CancellationToken cancellationToken = default);

    void CreateRange(IEnumerable<BankNotification> notifications);
}
