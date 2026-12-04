using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.UserDevices.Specifications;

internal sealed class UserDeviceByKeySpecification : BaseSpecification<UserDevice>
{
    public UserDeviceByKeySpecification(
        string createdBy,
        string deviceKey)
        : base(d => d.CreatedBy == createdBy && d.DeviceKey == deviceKey)
    {
        Tracking = true;
    }
}
