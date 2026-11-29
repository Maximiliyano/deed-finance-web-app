using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.UserDevices.Specifications;

internal sealed class UserDevicesByUserSpecification : BaseSpecification<UserDevice>
{
    public UserDevicesByUserSpecification(string createdBy)
        : base(d => d.CreatedBy == createdBy)
    {
        ApplyOrderByDescending(d => d.LastSeenAt);
    }
}
