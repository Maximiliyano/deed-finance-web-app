using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;

namespace Deed.Application.BankNotifications.Import;

internal static class BankCapitalRepositoryExtensions
{
    internal static Task<Capital?> GetTrackedAsync(
        this ICapitalRepository repository,
        int id,
        string createdBy,
        CancellationToken cancellationToken)
        => repository.GetAsync(new CapitalByIdSpecification(id, createdBy, tracking: true), cancellationToken);
}
