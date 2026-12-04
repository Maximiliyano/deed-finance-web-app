using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Expenses.Specifications;

internal sealed class ExpenseByBankExternalIdSpecification : BaseSpecification<Expense>
{
    public ExpenseByBankExternalIdSpecification(
        string createdBy,
        int capitalId,
        string externalId)
        : base(e => e.CreatedBy == createdBy && e.CapitalId == capitalId && e.BankExternalId == externalId)
    {
        Tracking = true;
    }
}
