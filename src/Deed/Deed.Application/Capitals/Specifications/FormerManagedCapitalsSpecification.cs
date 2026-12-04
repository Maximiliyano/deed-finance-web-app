using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.Capitals.Specifications;

internal sealed class FormerManagedCapitalsSpecification : BaseSpecification<Capital>
{
    public FormerManagedCapitalsSpecification(
        string createdBy,
        IReadOnlyCollection<int> formerConnectionIds,
        CurrencyType currency,
        bool tracking = false)
        : base(c => c.CreatedBy == createdBy
            && !c.IsManaged
            && c.Currency == currency
            && c.BankConnectionId != null
            && formerConnectionIds.Contains(c.BankConnectionId.Value))
    {
        Tracking = tracking;

        ApplyOrderBy(c => c.Id);
    }
}
