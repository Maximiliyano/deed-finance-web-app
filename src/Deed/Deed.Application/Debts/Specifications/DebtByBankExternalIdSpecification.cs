using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Debts.Specifications;

internal sealed class DebtByBankExternalIdSpecification : BaseSpecification<Debt>
{
    public DebtByBankExternalIdSpecification(
        string createdBy,
        string externalId)
        : base(d => d.CreatedBy == createdBy && d.BankExternalId == externalId)
    {
        Tracking = true;
    }
}
