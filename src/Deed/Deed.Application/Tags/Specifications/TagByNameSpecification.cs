using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Tags.Specifications;

internal sealed class TagByNameSpecification : BaseSpecification<Tag>
{
    public TagByNameSpecification(
        string name,
        bool tracking = false)
        : base(et => et.Name == name)
    {
        Tracking = tracking;
    }
}
