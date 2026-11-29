using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.UserDevices.Specifications;

internal sealed class NewUserDevicesSpecification : BaseSpecification<UserDevice>
{
    public NewUserDevicesSpecification(string createdBy)
        : base(d => d.CreatedBy == createdBy && !d.IsAcknowledged)
    {
        Tracking = true;
    }
}
