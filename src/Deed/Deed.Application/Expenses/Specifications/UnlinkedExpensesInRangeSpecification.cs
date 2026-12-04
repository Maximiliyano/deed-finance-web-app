using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Expenses.Specifications;

internal sealed class UnlinkedExpensesInRangeSpecification : BaseSpecification<Expense>
{
    public UnlinkedExpensesInRangeSpecification(
        string createdBy,
        int capitalId,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(e => e.CreatedBy == createdBy
            && e.CapitalId == capitalId
            && e.BankExternalId == null
            && e.PaymentDate >= from
            && e.PaymentDate <= to)
    {
    }
}
