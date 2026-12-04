using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Transfers.Specifications;

internal sealed class TransferByIdSpecification : BaseSpecification<Transfer>
{
    public TransferByIdSpecification(
        int id,
        string? createdBy = null,
        bool tracking = false)
        : base(t => t.Id == id && (createdBy == null || t.CreatedBy == createdBy))
    {
        if (tracking)
        {
            Tracking = true;
        }
    }
}
