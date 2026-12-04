using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Incomes.Specifications;

internal sealed class IncomeByBankExternalIdSpecification : BaseSpecification<Income>
{
    public IncomeByBankExternalIdSpecification(
        string createdBy,
        int capitalId,
        string externalId)
        : base(i => i.CreatedBy == createdBy && i.CapitalId == capitalId && i.BankExternalId == externalId)
    {
        Tracking = true;
    }
}
