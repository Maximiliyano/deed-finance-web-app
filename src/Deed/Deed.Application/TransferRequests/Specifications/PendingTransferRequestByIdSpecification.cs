using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.TransferRequests.Specifications;

internal sealed class PendingTransferRequestByIdSpecification : BaseSpecification<TransferRequest>
{
    public PendingTransferRequestByIdSpecification(
        int id,
        string userId,
        bool asRecipient)
        : base(r => r.Id == id
            && r.Status == TransferRequestStatus.Pending
            && (asRecipient ? r.RecipientUserId == userId : r.CreatedBy == userId))
    {
        Tracking = true;
    }
}
