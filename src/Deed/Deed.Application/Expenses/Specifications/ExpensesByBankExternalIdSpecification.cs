using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Expenses.Specifications;

internal sealed class ExpensesByBankExternalIdSpecification : BaseSpecification<Expense>
{
    public ExpensesByBankExternalIdSpecification(
        string createdBy,
        IReadOnlyCollection<int> capitalIds,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(e =>
            e.CreatedBy == createdBy &&
            e.BankExternalId != null &&
            capitalIds.Contains(e.CapitalId) &&
            e.PaymentDate >= from &&
            e.PaymentDate <= to)
    {
        Tracking = true;
    }
}
