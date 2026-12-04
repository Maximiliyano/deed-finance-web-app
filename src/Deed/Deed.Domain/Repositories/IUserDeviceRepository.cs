using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public interface IUserDeviceRepository
{
    Task<IEnumerable<UserDevice>> GetAllAsync(
        ISpecification<UserDevice> specification,
        CancellationToken cancellationToken = default);

    Task<UserDevice?> GetAsync(
        ISpecification<UserDevice> specification,
        CancellationToken cancellationToken = default);

    Task<bool> AnyAsync(
        ISpecification<UserDevice> specification,
        CancellationToken cancellationToken = default);

    void Create(UserDevice device);

    void Delete(UserDevice device);
}
