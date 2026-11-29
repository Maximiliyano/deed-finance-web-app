using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankConnections.Specifications;

internal sealed class LinkedBankConnectionsSpecification : BaseSpecification<BankConnection>
{
    public LinkedBankConnectionsSpecification(string createdBy, IReadOnlyCollection<int> ids)
        : base(c =>
            c.CreatedBy == createdBy &&
            ids.Contains(c.Id) &&
            c.Status == BankConnectionStatus.Active &&
            !c.IsExcluded &&
            c.CapitalId != null)
    {
        Tracking = false;
    }
}
