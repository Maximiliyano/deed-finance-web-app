using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Capitals.Specifications;

internal sealed class CapitalByIdSpecification : BaseSpecification<Capital>
{
    public CapitalByIdSpecification(
        int id,
        string? createdBy = null,
        bool tracking = false) : base(c => c.Id == id && (createdBy == null || c.CreatedBy == createdBy))
    {
        if (tracking)
        {
            Tracking = true;
        }
    }
}
