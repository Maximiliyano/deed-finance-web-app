using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class BankNotificationByExternalIdSpecification : BaseSpecification<BankNotification>
{
    public BankNotificationByExternalIdSpecification(
        string createdBy,
        string externalId)
        : base(n => n.CreatedBy == createdBy && n.ExternalId == externalId)
    {
        Tracking = true;
    }
}
