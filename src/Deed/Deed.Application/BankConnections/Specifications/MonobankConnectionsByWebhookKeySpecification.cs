using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankConnections.Specifications;

internal sealed class MonobankConnectionsByWebhookKeySpecification : BaseSpecification<BankConnection>
{
    public MonobankConnectionsByWebhookKeySpecification(string key)
        : base(c => c.Provider == BankProvider.Monobank && c.WebhookKey == key)
    {
        Tracking = true;
    }
}
