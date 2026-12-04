using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Incomes.Specifications;

internal sealed class UnlinkedIncomesInRangeSpecification : BaseSpecification<Income>
{
    public UnlinkedIncomesInRangeSpecification(
        string createdBy,
        int capitalId,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(i => i.CreatedBy == createdBy
            && i.CapitalId == capitalId
            && i.BankExternalId == null
            && i.PaymentDate >= from
            && i.PaymentDate <= to)
    {
    }
}
