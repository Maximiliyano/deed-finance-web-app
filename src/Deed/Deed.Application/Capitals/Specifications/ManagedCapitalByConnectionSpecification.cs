using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Capitals.Specifications;

internal sealed class ManagedCapitalByConnectionSpecification : BaseSpecification<Capital>
{
    public ManagedCapitalByConnectionSpecification(
        int connectionId,
        string createdBy,
        bool tracking = false)
        : base(c => c.CreatedBy == createdBy && c.IsManaged && c.BankConnectionId == connectionId)
    {
        Tracking = tracking;
    }
}
