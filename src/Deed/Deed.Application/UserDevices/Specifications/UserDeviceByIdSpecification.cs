using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.UserDevices.Specifications;

internal sealed class UserDeviceByIdSpecification : BaseSpecification<UserDevice>
{
    public UserDeviceByIdSpecification(
        int id,
        string createdBy)
        : base(d => d.Id == id && d.CreatedBy == createdBy)
    {
        Tracking = true;
    }
}
