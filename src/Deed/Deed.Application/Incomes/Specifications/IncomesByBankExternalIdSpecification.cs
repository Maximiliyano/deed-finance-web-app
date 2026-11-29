using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Incomes.Specifications;

internal sealed class IncomesByBankExternalIdSpecification : BaseSpecification<Income>
{
    public IncomesByBankExternalIdSpecification(
        string createdBy,
        IReadOnlyCollection<int> capitalIds,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(i =>
            i.CreatedBy == createdBy &&
            i.BankExternalId != null &&
            capitalIds.Contains(i.CapitalId) &&
            i.PaymentDate >= from &&
            i.PaymentDate <= to)
    {
        Tracking = true;
    }
}
