using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.TransferRequests.Specifications;

internal sealed class PendingTransferRequestsSpecification : BaseSpecification<TransferRequest>
{
    public PendingTransferRequestsSpecification(
        string userId,
        bool incoming)
        : base(r => r.Status == TransferRequestStatus.Pending
            && (incoming ? r.RecipientUserId == userId : r.CreatedBy == userId))
    {
        ApplyOrderByDescending(r => r.CreatedAt);
    }
}
