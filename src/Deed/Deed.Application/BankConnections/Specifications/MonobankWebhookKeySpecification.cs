using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankConnections.Specifications;

internal sealed class MonobankWebhookKeySpecification : BaseSpecification<BankConnection>
{
    public MonobankWebhookKeySpecification(string createdBy)
        : base(c => c.CreatedBy == createdBy && c.Provider == BankProvider.Monobank && c.WebhookKey != null)
    {
        ApplyOrderBy(c => c.Id);
    }
}
