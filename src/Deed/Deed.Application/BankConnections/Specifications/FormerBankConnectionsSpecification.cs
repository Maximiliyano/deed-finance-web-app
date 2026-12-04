using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankConnections.Specifications;

internal sealed class FormerBankConnectionsSpecification : BaseSpecification<BankConnection>
{
    public FormerBankConnectionsSpecification(
        string createdBy,
        BankProvider provider,
        string accountIban,
        int currentConnectionId)
        : base(c => c.CreatedBy == createdBy
            && c.Provider == provider
            && c.AccountIban == accountIban
            && c.IsDeleted
            && c.Id != currentConnectionId)
    {
        IgnoreQueryFilter = true;
    }
}
