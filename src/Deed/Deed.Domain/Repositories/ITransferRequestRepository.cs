using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface ITransferRequestRepository
{
    Task<TransferRequest?> GetAsync(
        ISpecification<TransferRequest> specification,
        CancellationToken cancellationToken = default);

    Task<IEnumerable<TransferRequest>> GetAllAsync(
        ISpecification<TransferRequest> specification,
        CancellationToken cancellationToken = default);

    void Create(TransferRequest request);
}
