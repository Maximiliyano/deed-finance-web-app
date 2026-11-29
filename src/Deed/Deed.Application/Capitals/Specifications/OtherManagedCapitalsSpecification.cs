using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Capitals.Specifications;

internal sealed class OtherManagedCapitalsSpecification : BaseSpecification<Capital>
{
    public OtherManagedCapitalsSpecification(string createdBy, int excludedCapitalId, bool tracking = false)
        : base(c => c.CreatedBy == createdBy && c.IsManaged && c.BankConnectionId != null && c.Id != excludedCapitalId)
    {
        Tracking = tracking;
    }
}
