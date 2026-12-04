using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Capitals.Specifications;

internal sealed class ManagedCapitalsByConnectionsSpecification : BaseSpecification<Capital>
{
    public ManagedCapitalsByConnectionsSpecification(
        string createdBy,
        IReadOnlyCollection<int> connectionIds,
        bool tracking = false)
        : base(c => c.CreatedBy == createdBy && c.IsManaged && c.BankConnectionId != null && connectionIds.Contains(c.BankConnectionId.Value))
    {
        Tracking = tracking;
    }
}
