using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.TransferRequests.Specifications;

internal sealed class CapitalForRefundSpecification : BaseSpecification<Capital>
{
    public CapitalForRefundSpecification(
        int id,
        string createdBy)
        : base(c => c.Id == id && c.CreatedBy == createdBy)
    {
        Tracking = true;
        IgnoreQueryFilter = true;
    }
}
